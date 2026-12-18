const request = require('supertest');
const http = require('http');
const net = require('net');
const fs = require('fs');
const os = require('os');
const path = require('path');
const app = require('../../app');
const { Project } = require('../../models');
const { attachUpgrade } = require('../../services/claudeTerminalProxy');
const { createTestUser } = require('../helpers/testUtils');

const envNames = [
    'CLAUDE_TERMINAL_SOCKET',
    'CLAUDE_TERMINAL_CREDENTIAL',
    'CLAUDE_TERMINAL_ALLOWED_EMAILS',
    'TUDUDI_BASE_PATH',
    'CLAUDE_TERMINAL_UPLOAD_DIR',
    'CLAUDE_TERMINAL_UPLOAD_HOST_DIR',
];
const originalEnv = Object.fromEntries(
    envNames.map((name) => [name, process.env[name]])
);
const uid = 'project123';
const basic = `Basic ${Buffer.from('terminal:test-password').toString('base64')}`;

function listen(server, address) {
    return new Promise((resolve, reject) => {
        server.once('error', reject);
        server.listen(address, resolve);
    });
}

function close(server) {
    return new Promise((resolve) => server.close(resolve));
}

describe('Claude terminal session proxy', () => {
    let agent;
    let cookie;
    let user;
    let upstream;
    let server;
    let dir;
    let lastRequest;
    let lastUpgrade;
    let sockets;

    beforeEach(async () => {
        for (const name of envNames) delete process.env[name];
        sockets = new Set();
        dir = fs.mkdtempSync(path.join(os.tmpdir(), 'ttyd-test-'));
        process.env.CLAUDE_TERMINAL_SOCKET = path.join(dir, 'ttyd.sock');
        process.env.CLAUDE_TERMINAL_CREDENTIAL = 'terminal:test-password';
        process.env.CLAUDE_TERMINAL_ALLOWED_EMAILS =
            ' TEST@EXAMPLE.COM, second@example.com ';
        upstream = http.createServer((req, res) => {
            lastRequest = { url: req.url, headers: req.headers };
            res.setHeader('Cache-Control', 'public');
            res.setHeader('X-Frame-Options', 'DENY');
            res.setHeader(
                'Content-Security-Policy',
                "default-src 'self'; frame-ancestors 'none'"
            );
            res.end(JSON.stringify(lastRequest));
        });
        upstream.on('upgrade', (req, socket, head) => {
            lastUpgrade = { url: req.url, headers: req.headers };
            socket.write(
                'HTTP/1.1 101 Switching Protocols\r\n' +
                    'Connection: Upgrade\r\nUpgrade: websocket\r\n\r\n' +
                    'upstream-ready'
            );
            if (head.length) socket.write(head);
            socket.on('data', (data) => socket.write(data));
        });
        upstream.on('connection', (socket) => {
            sockets.add(socket);
            socket.on('close', () => sockets.delete(socket));
        });
        await listen(upstream, process.env.CLAUDE_TERMINAL_SOCKET);
        server = http.createServer(app);
        attachUpgrade(server, app.claudeTerminalSessionMiddleware);
        server.on('connection', (socket) => {
            sockets.add(socket);
            socket.on('close', () => sockets.delete(socket));
        });
        await listen(server, { host: '127.0.0.1', port: 0 });
        user = await createTestUser();
        await Project.create({ uid, name: 'Owned project', user_id: user.id });
        const other = await createTestUser({ email: 'other@example.com' });
        await Project.create({
            uid: 'other123',
            name: 'Other project',
            user_id: other.id,
        });
        agent = request.agent(server);
        const login = await agent.post('/api/login').send({
            email: user.email,
            password: 'password123',
        });
        expect(login.status).toBe(200);
        cookie = login.headers['set-cookie']
            .map((value) => value.split(';')[0])
            .join('; ');
        lastRequest = undefined;
        lastUpgrade = undefined;
    });

    afterEach(async () => {
        for (const socket of sockets) socket.destroy();
        await Promise.all([close(server), close(upstream)]);
        fs.rmSync(dir, { recursive: true, force: true });
        for (const name of envNames) {
            if (originalEnv[name] === undefined) delete process.env[name];
            else process.env[name] = originalEnv[name];
        }
    });

    // Preserve the raw path: URL clients may normalize encoded dot segments
    // before the proxy receives them, which would invalidate traversal tests.
    function rawHttp(url) {
        return new Promise((resolve, reject) => {
            const req = http.get(
                {
                    hostname: '127.0.0.1',
                    port: server.address().port,
                    path: url,
                    headers: { cookie },
                },
                (res) => {
                    res.resume();
                    res.on('end', () => resolve(res.statusCode));
                }
            );
            req.on('error', reject);
        });
    }

    async function bearer() {
        const response = await agent
            .post('/api/profile/api-keys')
            .send({ name: 'Terminal test' });
        expect(response.status).toBe(201);
        return `Bearer ${response.body.token}`;
    }

    // A raw client lets the test inspect the handshake and confirm that bytes
    // arriving with the headers and later bytes both survive the tunnel.
    function upgrade(url, options = {}) {
        return new Promise((resolve, reject) => {
            const socket = net.connect(server.address().port, '127.0.0.1');
            let data = '';
            let sentPayload = false;
            const timer = setTimeout(() => {
                socket.destroy();
                reject(new Error('Upgrade test timed out'));
            }, 3000);
            const finish = () => {
                clearTimeout(timer);
                socket.destroy();
                resolve(data);
            };
            socket.on('error', (error) => {
                clearTimeout(timer);
                reject(error);
            });
            socket.on('connect', () => {
                socket.write(
                    `GET ${url} HTTP/1.1\r\nHost: localhost\r\n` +
                        'Connection: Upgrade\r\nUpgrade: websocket\r\n' +
                        'Sec-WebSocket-Version: 13\r\n' +
                        'Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n' +
                        (options.cookie === false
                            ? ''
                            : `Cookie: ${cookie}\r\n`) +
                        (options.origin ? `Origin: ${options.origin}\r\n` : '') +
                        (options.authorization
                            ? `Authorization: ${options.authorization}\r\n`
                            : '') +
                        '\r\n' +
                        (options.head || '')
                );
            });
            socket.on('data', (chunk) => {
                data += chunk.toString();
                if (
                    options.echo &&
                    data.includes('upstream-ready') &&
                    !sentPayload
                ) {
                    sentPayload = true;
                    socket.write('client-payload');
                }
                if (
                    options.echo &&
                    data.includes('client-payload') &&
                    (!options.head || data.includes(options.head))
                ) {
                    finish();
                }
            });
            socket.on('end', finish);
        });
    }

    it('requires a browser session for config on both API aliases', async () => {
        expect(
            (await request(server).get('/api/claude-terminal/config')).status
        ).toBe(401);
        const authorization = await bearer();
        expect(
            (
                await request(server)
                    .get(
                        `/api/${process.env.API_VERSION || 'v1'}/claude-terminal/config`
                    )
                    .set('Authorization', authorization)
            ).status
        ).toBe(401);
    });

    it('enables allowlisted sessions with the application base path', async () => {
        let response = await agent.get('/api/claude-terminal/config');
        expect(response.body).toEqual({
            enabled: true,
            upload_enabled: false,
            base_url: '/claude-terminal/',
            default_project: { uid, name: 'Owned project' },
        });
        expect(response.headers['cache-control']).toBe('no-store');
        process.env.TUDUDI_BASE_PATH = 'tududi/';
        response = await agent.get('/api/claude-terminal/config');
        expect(response.body).toEqual({
            enabled: true,
            upload_enabled: false,
            base_url: '/tududi/claude-terminal/',
            default_project: { uid, name: 'Owned project' },
        });
        expect(
            (await agent.get(`/tududi/claude-terminal/?arg=${uid}`)).status
        ).toBe(200);
        process.env.CLAUDE_TERMINAL_ALLOWED_EMAILS = 'other@example.com';
        expect(
            (await agent.get('/api/claude-terminal/config')).body
        ).toEqual({ enabled: false, upload_enabled: false });
        expect(
            (await agent.get(`/claude-terminal/?arg=${uid}`)).status
        ).toBe(403);
    });

    it('returns no default project for a user without own projects', async () => {
        await Project.destroy({ where: { user_id: user.id } });
        expect((await agent.get('/api/claude-terminal/config')).body).toEqual({
            enabled: true,
            upload_enabled: false,
            base_url: '/claude-terminal/',
            default_project: null,
        });
    });

    it.each(['CLAUDE_TERMINAL_SOCKET', 'CLAUDE_TERMINAL_ALLOWED_EMAILS'])(
        'disables config and proxy when %s is missing',
        async (name) => {
            delete process.env[name];
            expect(
                (await agent.get('/api/claude-terminal/config')).body
            ).toEqual({ enabled: false, upload_enabled: false });
            expect(
                (await agent.get(`/claude-terminal/?arg=${uid}`)).status
            ).toBe(404);
            expect(
                await upgrade(`/claude-terminal/ws?arg=${uid}`)
            ).toMatch(/^HTTP\/1.1 404/);
        }
    );

    it('rejects unauthenticated and Bearer-only HTTP requests', async () => {
        expect(
            (await request(server).get(`/claude-terminal/?arg=${uid}`)).status
        ).toBe(401);
        expect(
            (
                await request(server)
                    .get(`/claude-terminal/?arg=${uid}`)
                    .set('Authorization', await bearer())
            ).status
        ).toBe(401);
        expect(lastRequest).toBeUndefined();
    });

    it.each([
        '',
        '?arg=other123',
        '?arg=missing123',
        '?arg=bad-uid',
        '?arg=short',
        `?arg=${uid}&arg=${uid}`,
    ])(
        'rejects invalid, missing, duplicate or foreign project args: %s',
        async (query) => {
            expect(
                (await agent.get(`/claude-terminal/${query}`)).status
            ).toBe(404);
            expect(lastRequest).toBeUndefined();
        }
    );

    it('proxies HTTP with one uid and server Basic auth', async () => {
        const response = await agent
            .get(`/claude-terminal/?arg=${uid}&name=secret&command=sh`)
            .set('Authorization', 'Basic browser-secret');
        expect(response.status).toBe(200);
        expect(lastRequest.url).toBe(`/?arg=${uid}`);
        expect(lastRequest.headers.authorization).toBe(basic);
        expect(lastRequest.headers.cookie).toBeUndefined();
        expect(response.headers['cache-control']).toBe('no-store');
        expect(response.headers['referrer-policy']).toBe('no-referrer');
        expect(response.headers['x-frame-options']).toBe('SAMEORIGIN');
        expect(response.headers['content-security-policy']).toContain(
            "frame-ancestors 'self'"
        );
        expect(response.headers['content-security-policy']).not.toContain(
            "'none'"
        );
    });

    it('works without a ttyd credential and sends no Authorization', async () => {
        delete process.env.CLAUDE_TERMINAL_CREDENTIAL;
        const response = await agent
            .get(`/claude-terminal/?arg=${uid}`)
            .set('Authorization', 'Basic browser-secret');
        expect(response.status).toBe(200);
        expect(lastRequest.url).toBe(`/?arg=${uid}`);
        expect(lastRequest.headers.authorization).toBeUndefined();
    });

    it('authenticates queryless helpers and requires uid on index/ws', async () => {
        for (const endpoint of ['token', 'app.js']) {
            expect(
                (await agent.get(`/claude-terminal/${endpoint}?unused=value`)).status
            ).toBe(200);
            expect(lastRequest.url).toBe(`/${endpoint}`);
            expect(lastRequest.headers.authorization).toBe(basic);
            expect(
                (await request(server).get(`/claude-terminal/${endpoint}`)).status
            ).toBe(401);
        }
        expect(
            (await agent.get('/claude-terminal/index.html')).status
        ).toBe(404);
        expect((await agent.get('/claude-terminal/ws')).status).toBe(404);
        process.env.CLAUDE_TERMINAL_ALLOWED_EMAILS = 'other@example.com';
        expect((await agent.get('/claude-terminal/token')).status).toBe(403);
    });

    it('redirects the slashless index while retaining only the validated uid', async () => {
        const response = await agent.get(`/claude-terminal?arg=${uid}&extra=x`);
        expect(response.status).toBe(302);
        expect(response.headers.location).toBe(`/claude-terminal/?arg=${uid}`);
    });

    it.each([
        '//token',
        '/%2e%2e/token',
        '/%252e%252e/token',
        '/%2f%2ftoken',
        '/%5c..%5ctoken',
    ])(
        'rejects ambiguous paths: %s',
        async (suffix) => {
            expect(await rawHttp(`/claude-terminal${suffix}`)).toBe(404);
            expect(lastRequest).toBeUndefined();
        }
    );

    it('keeps the prefix boundary exact', async () => {
        await agent.get(`/claude-terminal-extra/?arg=${uid}`);
        expect(lastRequest).toBeUndefined();
    });

    it('requires a session and rejects Bearer-only upgrades', async () => {
        expect(
            await upgrade(`/claude-terminal/ws?arg=${uid}`, { cookie: false })
        ).toMatch(/^HTTP\/1.1 401/);
        expect(
            await upgrade(`/claude-terminal/ws?arg=${uid}`, {
                cookie: false,
                authorization: await bearer(),
            })
        ).toMatch(/^HTTP\/1.1 401/);
        expect(lastUpgrade).toBeUndefined();
    });

    it('closes upgrades to non-terminal paths, also when disabled', async () => {
        expect(await upgrade('/api/health', { cookie: false })).toMatch(
            /^HTTP\/1.1 404/
        );
        delete process.env.CLAUDE_TERMINAL_SOCKET;
        expect(await upgrade('/api/health', { cookie: false })).toMatch(
            /^HTTP\/1.1 404/
        );
        // A client reset during an unmatched upgrade must not crash the server.
        const socket = net.connect(server.address().port, '127.0.0.1');
        await new Promise((resolve) => socket.on('connect', resolve));
        socket.write(
            'GET /api/health HTTP/1.1\r\nHost: localhost\r\n' +
                'Connection: Upgrade\r\nUpgrade: websocket\r\n\r\n'
        );
        socket.resetAndDestroy();
        await new Promise((resolve) => setTimeout(resolve, 100));
        expect((await agent.get('/api/health')).status).toBe(200);
        expect(lastUpgrade).toBeUndefined();
    });

    it('rejects disallowed upgrade users', async () => {
        process.env.CLAUDE_TERMINAL_ALLOWED_EMAILS = 'other@example.com';
        expect(
            await upgrade(`/claude-terminal/ws?arg=${uid}`)
        ).toMatch(/^HTTP\/1.1 403/);
        expect(lastUpgrade).toBeUndefined();
    });

    it.each([
        '',
        '?arg=other123',
        '?arg=missing123',
        '?arg=bad-uid',
        `?arg=${uid}&arg=${uid}`,
    ])(
        'rejects missing, invalid, duplicate and foreign upgrade uid: %s',
        async (query) => {
            expect(
                await upgrade(`/claude-terminal/ws${query}`)
            ).toMatch(/^HTTP\/1.1 404/);
            expect(lastUpgrade).toBeUndefined();
        }
    );

    it.each(['https://attacker.example', 'null', 'https://localhost:9999'])(
        'rejects a cross-origin upgrade: %s',
        async (origin) => {
            expect(
                await upgrade(`/claude-terminal/ws?arg=${uid}`, { origin })
            ).toMatch(/^HTTP\/1.1 403/);
            expect(lastUpgrade).toBeUndefined();
        }
    );

    it('forwards the validated handshake and pipes data in both directions', async () => {
        const response = await upgrade(
            `/claude-terminal/ws?arg=${uid}&extra=discard`,
            {
                origin: 'http://localhost',
                authorization: 'Basic browser-secret',
                echo: true,
                head: 'early-payload',
            }
        );
        expect(response).toMatch(/^HTTP\/1.1 101/);
        expect(response).toContain('Cache-Control: no-store');
        expect(response).toContain('Referrer-Policy: no-referrer');
        expect(response).toContain('upstream-ready');
        expect(response).toContain('client-payload');
        expect(response).toContain('early-payload');
        expect(lastUpgrade.url).toBe(`/ws?arg=${uid}`);
        expect(lastUpgrade.headers.authorization).toBe(basic);
        expect(lastUpgrade.headers.cookie).toBeUndefined();
    });

    it('supports prefixed upgrades and rejects non-ws and traversal paths', async () => {
        process.env.TUDUDI_BASE_PATH = '/tududi';
        expect(
            await upgrade(`/tududi/claude-terminal/ws?arg=${uid}`, { echo: true })
        ).toMatch(/^HTTP\/1.1 101/);
        for (const endpoint of ['token', '//ws', '%2e%2e/ws']) {
            expect(
                await upgrade(`/claude-terminal/${endpoint}?arg=${uid}`)
            ).toMatch(/^HTTP\/1.1 404/);
        }
    });

    it('returns 502 for HTTP and upgrade when ttyd is unavailable', async () => {
        process.env.CLAUDE_TERMINAL_SOCKET = path.join(dir, 'missing.sock');
        expect(
            (await agent.get(`/claude-terminal/?arg=${uid}`)).status
        ).toBe(502);
        expect(
            await upgrade(`/claude-terminal/ws?arg=${uid}`)
        ).toMatch(/^HTTP\/1.1 502/);
        expect((await agent.get('/api/health')).status).toBe(200);
    });

    it('returns 502 for a rejected upstream upgrade', async () => {
        upstream.removeAllListeners('upgrade');
        upstream.on('upgrade', (_req, socket) =>
            socket.end(
                'HTTP/1.1 401 Unauthorized\r\nContent-Length: 0\r\n\r\n'
            )
        );
        expect(
            await upgrade(`/claude-terminal/ws?arg=${uid}`)
        ).toMatch(/^HTTP\/1.1 502/);
    });
});
