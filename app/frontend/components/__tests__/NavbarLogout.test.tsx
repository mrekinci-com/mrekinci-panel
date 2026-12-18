import React from 'react';
import { afterEach, beforeEach, expect, jest, test } from '@jest/globals';
import {
    render,
    fireEvent,
    screen,
    waitFor,
    cleanup,
} from '@testing-library/react';
import { MemoryRouter, useLocation } from 'react-router-dom';
import Navbar from '../Navbar';

jest.mock('react-i18next', () => ({
    useTranslation: () => ({
        t: (key: string, fallback: string) => fallback || key,
    }),
}));
jest.mock('@heroicons/react/24/solid', () => ({
    UserIcon: () => <span data-testid="user-icon" />,
    Bars3Icon: () => null,
    BoltIcon: () => null,
    InboxIcon: () => null,
}));
jest.mock('@heroicons/react/24/outline', () => ({
    EnvelopeIcon: () => null,
    MagnifyingGlassIcon: () => null,
    Cog6ToothIcon: () => null,
    UsersIcon: () => null,
    InformationCircleIcon: () => null,
    ArrowRightOnRectangleIcon: () => null,
    CheckCircleIcon: () => null,
    UserPlusIcon: () => null,
    XMarkIcon: () => null,
}));
jest.mock('../Shared/PomodoroTimer', () => () => null);
jest.mock('../UniversalSearch/UniversalSearch', () => () => null);
jest.mock('../Notifications/NotificationsDropdown', () => () => null);

const originalLocation = window.location;
const originalFetch = global.fetch;
let assign: ReturnType<typeof jest.fn>;
let clearUser: ReturnType<typeof jest.fn>;

beforeEach(() => {
    assign = jest.fn();
    clearUser = jest.fn();
    Object.defineProperty(window, 'location', {
        configurable: true,
        value: { hostname: 'panel.example.com', assign },
    });
    // The server decides (fullReload: request came through the public gate host).
    global.fetch = jest.fn(async (url: any) => ({
        ok: true,
        json: async () =>
            String(url).endsWith('/profile')
                ? { pomodoro_enabled: false }
                : { message: 'Logged out successfully', fullReload: true },
    })) as any;
});

afterEach(() => {
    cleanup();
    Object.defineProperty(window, 'location', {
        configurable: true,
        value: originalLocation,
    });
    global.fetch = originalFetch;
    jest.restoreAllMocks();
});

function CurrentPath() {
    return <output data-testid="path">{useLocation().pathname}</output>;
}

function mount() {
    render(
        <MemoryRouter initialEntries={['/']}>
            <Navbar
                isDarkMode={false}
                toggleDarkMode={() => {}}
                currentUser={{ email: 'owner@example.test' }}
                setCurrentUser={clearUser as any}
                isSidebarOpen={false}
                setIsSidebarOpen={() => {}}
                openTaskModal={() => {}}
            />
            <CurrentPath />
        </MemoryRouter>
    );
    fireEvent.click(screen.getByTestId('user-icon').closest('button')!);
    fireEvent.click(screen.getByRole('button', { name: 'Logout' }));
}

test('public logout clears the user and opens the Tududi password login', async () => {
    mount();
    await waitFor(() => expect(assign).toHaveBeenCalledWith('/login'));
    expect(global.fetch).toHaveBeenCalledWith('/api/logout', {
        method: 'GET',
        credentials: 'include',
    });
    expect(clearUser).toHaveBeenCalledWith(null);
    expect(screen.getByTestId('path').textContent).toBe('/');
});

test('private logout preserves existing password login navigation', async () => {
    global.fetch = jest.fn(async (url: any) => ({
        ok: true,
        json: async () =>
            String(url).endsWith('/profile')
                ? { pomodoro_enabled: false }
                : { message: 'Logged out successfully', fullReload: false },
    })) as any;
    mount();
    await waitFor(() =>
        expect(screen.getByTestId('path').textContent).toBe('/login')
    );
    expect(assign).not.toHaveBeenCalled();
});

test('failed logout does not clear user or navigate to another entry page', async () => {
    jest.spyOn(console, 'error').mockImplementation(() => {});
    global.fetch = jest.fn(async (url: any) => ({
        ok: !String(url).endsWith('/logout'),
        json: async () => ({}),
    })) as any;
    mount();
    await waitFor(() => expect(console.error).toHaveBeenCalled());
    expect(clearUser).not.toHaveBeenCalled();
    expect(assign).not.toHaveBeenCalled();
    expect(screen.getByTestId('path').textContent).toBe('/');
});

test.each(['My workspace', null, ''])(
    'navbar displays application name %p',
    async (app_title) => {
        global.fetch = jest.fn(async () => ({
            ok: true,
            json: async () => ({ app_title, pomodoro_enabled: false }),
        })) as any;
        render(
            <MemoryRouter>
                <Navbar
                    isDarkMode={false}
                    toggleDarkMode={() => {}}
                    currentUser={{ email: 'owner@example.test' }}
                    setCurrentUser={clearUser as any}
                    isSidebarOpen={false}
                    setIsSidebarOpen={() => {}}
                    openTaskModal={() => {}}
                />
            </MemoryRouter>
        );
        await waitFor(() =>
            expect(screen.getByText(app_title || 'mrekinci')).toBeTruthy()
        );
        await waitFor(() =>
            expect(document.title).toBe(app_title || 'mrekinci')
        );
        fireEvent(
            window,
            new CustomEvent('appTitleUpdated', { detail: 'Renamed' })
        );
        expect(screen.getByText('Renamed')).toBeTruthy();
        expect(document.title).toBe('Renamed');
    }
);

test('avatar dropdown lists linked accounts and switches with reload', async () => {
    global.fetch = jest.fn(async (url: any) => ({
        ok: true,
        json: async () =>
            String(url).endsWith('/accounts')
                ? [
                      { id: 1, email: 'owner@example.test', active: true },
                      { id: 2, email: 'project@example.test', active: false },
                  ]
                : { pomodoro_enabled: false },
    })) as any;
    render(
        <MemoryRouter>
            <Navbar
                isDarkMode={false}
                toggleDarkMode={() => {}}
                currentUser={{ email: 'owner@example.test' }}
                setCurrentUser={clearUser as any}
                isSidebarOpen={false}
                setIsSidebarOpen={() => {}}
                openTaskModal={() => {}}
            />
        </MemoryRouter>
    );
    fireEvent.click(screen.getByTestId('user-icon').closest('button')!);
    fireEvent.click(
        await screen.findByRole('button', {
            name: 'Switch account: project@example.test',
        })
    );
    await waitFor(() =>
        expect(global.fetch).toHaveBeenCalledWith(
            '/api/accounts/switch',
            expect.objectContaining({ body: '{"user_id":2}' })
        )
    );
    await waitFor(() => expect(assign).toHaveBeenCalled());
});
