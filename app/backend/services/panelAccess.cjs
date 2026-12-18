'use strict';

// Mounted after express-session and BEFORE static files, uploads, API routes,
// logging, and the terminal proxy. Private origin/API traffic keeps its existing
// authentication. Every other request fails closed even before configuration.
// Deployment-specific addresses come from the environment (one codebase for every
// install): PANEL_PUBLIC_HOST = the public HTTPS host behind the external identity
// gate (empty: no public host); PANEL_PRIVATE_HOSTS = extra private addresses
// (LAN, VPN) next to localhost/127.0.0.1, comma separated, host or host:port.
// CORS origins must never widen this bypass to arbitrary hosts or ports.
const BASE_PRIVATE_HOSTS = ['localhost', '127.0.0.1'];
const HOST_PATTERN = /^[a-z0-9.-]+(?::\d{1,5})?$/;

function publicHost() {
    const host = normalizeHost(process.env.PANEL_PUBLIC_HOST || '');
    return HOST_PATTERN.test(host) ? host : '';
}

function publicOrigin() {
    const host = publicHost();
    return host ? `https://${host}` : null;
}

function privateHostsFromEnvironment() {
    const extra = String(process.env.PANEL_PRIVATE_HOSTS || '')
        .split(',')
        .map((value) => value.trim().toLowerCase())
        .filter((value) => HOST_PATTERN.test(value));
    const hosts = new Set();
    for (const host of [...BASE_PRIVATE_HOSTS, ...extra]) {
        hosts.add(host);
        if (!host.includes(':')) {
            hosts.add(`${host}:9292`);
            if (/^[1-9]\d{0,4}$/.test(process.env.PORT || ''))
                hosts.add(`${host}:${process.env.PORT}`);
        }
    }
    // Dockerfile HEALTHCHECK uses http://127.0.0.1:${PORT:-3002}/api/health.
    // Only that loopback authority gets the container's port exception.
    const port = process.env.PORT || '3002';
    if (/^[1-9]\d{0,4}$/.test(port) && Number(port) <= 65535) {
        hosts.add(`127.0.0.1:${port}`);
    }
    return hosts;
}

function normalizeHost(value) {
    return String(value || '')
        .trim()
        .toLowerCase()
        .replace(/:\d+$/, '')
        .replace(/\.+$/, '');
}

function isPublicRequest(req) {
    const host = publicHost();
    return !!host && normalizeHost(req?.headers?.host) === host;
}

function needsPublicGate(req, privateHosts) {
    const headers = req.headers || {};
    // Node keeps only the first Host value in req.headers. A duplicated Host
    // is ambiguous and must not inherit the first value's private bypass.
    const duplicateHost =
        Array.isArray(req.rawHeaders) &&
        req.rawHeaders.filter(
            (value, index) => index % 2 === 0 && value.toLowerCase() === 'host'
        ).length > 1;
    // Header presence (including an empty value) forces the external gate.
    // Do not trim, parse, or normalize private authorities beyond letter case.
    return (
        typeof headers.host !== 'string' ||
        duplicateHost ||
        !privateHosts.has(headers.host.toLowerCase()) ||
        ['cf-ray', 'cf-access-jwt-assertion', 'x-forwarded-host'].some((name) =>
            Object.hasOwn(headers, name)
        )
    );
}

function validateConfig(config) {
    if (
        !/^https:\/\/[a-z0-9-]+\.cloudflareaccess\.com$/.test(
            config.issuer || ''
        )
    ) {
        throw new Error('Cloudflare issuer configuration is required');
    }
    if (!/^[a-f0-9]{64}$/.test(config.audience || '')) {
        throw new Error('Cloudflare application AUD configuration is required');
    }
    if (
        typeof config.ownerEmail !== 'string' ||
        config.ownerEmail !== config.ownerEmail.trim().toLowerCase() ||
        !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(config.ownerEmail)
    ) {
        throw new Error('An exact normalized owner email is required');
    }
}

// Apply policy to segments rather than Express route patterns. The auth router
// uses strict=false/caseSensitive=false, and mounting it under /api also accepts
// repeated separators. Decode before splitting so encoded '/' and ';' cannot
// hide a forbidden endpoint. Ambiguous/malformed encodings fail closed.
function normalizedPathSegments(path) {
    let decoded = path;
    for (let depth = 0; depth < 8; depth++) {
        try {
            const next = decodeURIComponent(decoded);
            if (next === decoded) {
                return decoded
                    .split('/')
                    .map((segment) => segment.split(';')[0].toLowerCase())
                    .filter(Boolean);
            }
            decoded = next;
        } catch {
            return null;
        }
    }
    return null;
}

function securityHeaders(res, segments) {
    // Terminal documents are embedded by Tududi on the same origin.
    const terminal = segments?.[0] === 'claude-terminal';
    res.setHeader('Cache-Control', 'no-store');
    res.setHeader('Referrer-Policy', 'no-referrer');
    res.setHeader('X-Content-Type-Options', 'nosniff');
    res.setHeader('X-Frame-Options', terminal ? 'SAMEORIGIN' : 'DENY');
    if (terminal) {
        res.setHeader('Content-Security-Policy', "frame-ancestors 'self'");
    }
    res.setHeader('Strict-Transport-Security', 'max-age=31536000');
}

async function createPanelAccess(config, dependencies = {}) {
    const privateHosts = privateHostsFromEnvironment();
    validateConfig(config);
    const { jwtVerify, createRemoteJWKSet } = await import('jose');
    const keySet =
        dependencies.keySet ||
        createRemoteJWKSet(new URL(`${config.issuer}/cdn-cgi/access/certs`), {
            timeoutDuration: 4000,
            cooldownDuration: 30000,
            cacheMaxAge: 300000,
        });
    const clock = dependencies.clock || Date.now;
    const audit =
        dependencies.audit ||
        ((event) => console.info(`[panel-access] ${event}`));
    async function identity(req) {
        if (!isPublicRequest(req))
            throw new Error('Canonical public host required');
        if (req.headers['x-forwarded-proto'] !== 'https')
            throw new Error('HTTPS required');
        const token = req.headers['cf-access-jwt-assertion'];
        if (typeof token !== 'string' || token.length > 16384)
            throw new Error('Access token required');
        const { payload } = await jwtVerify(token, keySet, {
            issuer: config.issuer,
            audience: config.audience,
            algorithms: ['RS256'],
            requiredClaims: ['exp', 'iat', 'sub', 'email'],
            currentDate: new Date(clock()),
            clockTolerance: 0,
        });
        if (
            typeof payload.sub !== 'string' ||
            !payload.sub ||
            typeof payload.email !== 'string' ||
            payload.email.toLowerCase() !== config.ownerEmail ||
            payload.type !== 'app' ||
            payload.iat > Math.floor(clock() / 1000)
        ) {
            throw new Error('Owner identity required');
        }
        return {
            sub: payload.sub,
            email: payload.email.toLowerCase(),
            expiresAt: payload.exp * 1000,
        };
    }

    async function middleware(req, res, next) {
        if (!needsPublicGate(req, privateHosts)) {
            // A session previously used on HTTPS must still work on local HTTP.
            if (req.session?.cookie) req.session.cookie.secure = false;
            return next();
        }
        const segments = normalizedPathSegments(req.path);
        securityHeaders(res, segments);
        try {
            await identity(req);
        } catch {
            audit('access_denied');
            return res
                .status(403)
                .json({ error: 'Cloudflare Access doğrulaması gerekli.' });
        }

        // identity() requires the public host and forwarded HTTPS. Keep the
        // normal Tududi session/user and its existing 30-day lifetime.
        if (req.session?.cookie) req.session.cookie.secure = true;
        if (!segments) return res.status(403).end();
        const path = `/${segments.join('/')}`;
        if (req.method === 'GET' && path === '/panel-auth') {
            return res.redirect(303, '/login');
        }
        if (/^\/panel-auth\/(?:request|redeem)$/.test(path)) {
            return res
                .status(410)
                .json({ error: 'Telegram ile panel girişi kaldırıldı.' });
        }
        // Deny these segments anywhere below /api, independent of router
        // versions, mount behavior, strict routing or case sensitivity.
        if (
            segments[0] === 'api' &&
            segments
                .slice(1)
                .some((segment) =>
                    ['register', 'verify-email'].includes(segment)
                )
        ) {
            return res.status(403).end();
        }
        return next();
    }

    async function authorizeUpgrade(req) {
        if (!needsPublicGate(req, privateHosts)) return { allowed: true };
        if (!publicOrigin() || req.headers.origin !== publicOrigin())
            return { allowed: false };
        try {
            await identity(req);
            // The terminal proxy checks the Tududi session and email allowlist.
            return { allowed: true };
        } catch {
            return { allowed: false };
        }
    }

    return { middleware, authorizeUpgrade };
}

// Synchronous facade for Tududi's existing CommonJS app. Failed/missing config
// blocks every external request; it never downgrades to Tududi-only authentication.
function fromEnvironment(dependencies = {}) {
    const privateHosts = privateHostsFromEnvironment();
    let ready;
    if (
        process.env.PANEL_ACCESS_ENABLED === 'true' &&
        process.env.NODE_TLS_REJECT_UNAUTHORIZED !== '0'
    ) {
        const config = {
            issuer: process.env.PANEL_ACCESS_ISSUER,
            audience: process.env.PANEL_ACCESS_AUD,
            ownerEmail: process.env.PANEL_OWNER_EMAIL,
        };
        ready = createPanelAccess(config, dependencies).catch(() => {
            console.error('[panel-access] configuration_failed');
            return null;
        });
    } else {
        ready = Promise.resolve(null);
    }
    return {
        middleware: async (req, res, next) => {
            if (!needsPublicGate(req, privateHosts)) {
                if (req.session?.cookie) req.session.cookie.secure = false;
                return next();
            }
            const gate = await ready;
            if (!gate) {
                securityHeaders(res, normalizedPathSegments(req.path));
                return res
                    .status(503)
                    .json({ error: 'Panel erişimi henüz etkin değil.' });
            }
            return gate.middleware(req, res, next);
        },
        authorizeUpgrade: async (req) => {
            if (!needsPublicGate(req, privateHosts)) return { allowed: true };
            const gate = await ready;
            return gate ? gate.authorizeUpgrade(req) : { allowed: false };
        },
    };
}

module.exports = { createPanelAccess, fromEnvironment, isPublicRequest };
