import React from 'react';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import ClaudePage from '../ClaudePage';

jest.mock('react-i18next', () => ({
    useTranslation: () => ({ t: (_key: string, fallback: string) => fallback }),
}));
const originalFetch = global.fetch;
beforeEach(() => {
    global.fetch = jest.fn();
});
afterEach(() => {
    global.fetch = originalFetch;
});
const config = (uploadEnabled: boolean) => ({
    ok: true,
    json: async () => ({
        enabled: true,
        upload_enabled: uploadEnabled,
        base_url: '/claude-terminal/',
        default_project: { uid: 'project123', name: 'Project name is not sent' },
    }),
});

describe('ClaudePage', () => {
    it.each([false, true])('reads upload_enabled=%s and keeps the uid-only URL', async (enabled) => {
        (global.fetch as jest.Mock).mockResolvedValueOnce(config(enabled));
        render(<ClaudePage />);
        const frame = await screen.findByTitle('Claude');
        expect(frame).toHaveAttribute('src', '/claude-terminal/?arg=project123');
        expect(frame).toHaveAttribute('referrerpolicy', 'no-referrer');
        expect(screen.getByRole('link')).toHaveAttribute('href', '/claude-terminal/?arg=project123');
        expect(!!screen.queryByRole('button', { name: 'Add image' })).toBe(enabled);
        if (enabled) {
            expect(screen.getByLabelText('Select images')).toHaveAttribute('accept', 'image/*');
            expect(screen.getByLabelText('Select images')).toHaveAttribute('multiple');
        }
    });

    it('sends files picked on the full page in sequence', async () => {
        (global.fetch as jest.Mock)
            .mockResolvedValueOnce(config(true))
            .mockResolvedValueOnce({ ok: true, json: async () => ({ path: '/host/20261003-120000-00000005.png' }) })
            .mockResolvedValueOnce({ ok: true, json: async () => ({ path: '/host/20261003-120000-00000006.jpg' }) });
        render(<ClaudePage />);
        const frame = await screen.findByTitle('Claude') as HTMLIFrameElement;
        const term = {
            attachCustomKeyEventHandler: jest.fn(), hasSelection: jest.fn(),
            clearSelection: jest.fn(), paste: jest.fn(), focus: jest.fn(),
        };
        Object.assign(frame.contentWindow!, { term });
        fireEvent.load(frame);
        fireEvent.change(screen.getByLabelText('Select images'), {
            target: { files: [
                new File(['png'], 'a.png', { type: 'image/png' }),
                new File(['jpeg'], 'b.jpg', { type: 'image/jpeg' }),
            ] },
        });
        await waitFor(() => expect(term.paste).toHaveBeenCalledTimes(2));
        expect(term.paste.mock.calls).toEqual([['/host/20261003-120000-00000005.png '], ['/host/20261003-120000-00000006.jpg ']]);
        expect(term.focus).toHaveBeenCalled();
        expect(screen.getByRole('status')).toHaveTextContent('Image added');
        expect(global.fetch).toHaveBeenCalledTimes(3);
    });
});
