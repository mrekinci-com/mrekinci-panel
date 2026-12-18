import React from 'react';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import ClaudeTerminalPanel from '../ClaudeTerminalPanel';

jest.mock('react-i18next', () => ({
    useTranslation: () => ({
        t: (
            _key: string,
            value: string | { defaultValue: string; name: string }
        ) =>
            typeof value === 'string'
                ? value
                : value.defaultValue.replace('{{name}}', value.name),
    }),
}));

describe('ClaudeTerminalPanel', () => {
    beforeEach(() => localStorage.clear());

    const renderPanel = (isOpen = true, onClose = jest.fn(), uploadEnabled = false) =>
        render(
            <ClaudeTerminalPanel
                baseUrl="/claude-terminal/"
                projectUid="project123"
                projectName="İş & notlar? #1"
                isOpen={isOpen}
                uploadEnabled={uploadEnabled}
                onClose={onClose}
            >
                <div>Project content</div>
            </ClaudeTerminalPanel>
        );

    it('sends only the project uid and uses the same new-window URL', () => {
        renderPanel();
        const frame = screen.getByTitle('Claude · İş & notlar? #1');
        const url = frame.getAttribute('src') || '';
        expect(url).toBe('/claude-terminal/?arg=project123');
        expect(
            new URL(url, 'http://localhost').searchParams.getAll('arg')
        ).toEqual(['project123']);
        expect(url).not.toContain(encodeURIComponent('İş & notlar? #1'));
        expect(frame).toHaveAttribute('referrerpolicy', 'no-referrer');
        expect(frame).toHaveAttribute(
            'allow',
            'clipboard-read; clipboard-write'
        );
        expect(screen.getByRole('link')).toHaveAttribute('href', url);
    });

    it('preserves project content when closed and calls the close handler', () => {
        const closed = renderPanel(false);
        expect(screen.getByText('Project content')).toBeInTheDocument();
        expect(screen.queryByTitle('Claude · İş & notlar? #1')).toBeNull();
        closed.unmount();
        const onClose = jest.fn();
        renderPanel(true, onClose);
        fireEvent.click(
            screen.getByRole('button', { name: 'Close Claude panel' })
        );
        expect(onClose).toHaveBeenCalledTimes(1);
    });

    it('defaults to 50 percent and persists bounded keyboard resizing', () => {
        const view = renderPanel();
        const separator = screen.getByRole('separator');
        const frame = screen.getByTitle('Claude · İş & notlar? #1');
        expect(separator).toHaveAttribute('aria-valuenow', '50');
        fireEvent.keyDown(separator, { key: 'End' });
        fireEvent.keyDown(separator, { key: 'ArrowLeft' });
        expect(separator).toHaveAttribute('aria-valuenow', '70');
        fireEvent.keyDown(separator, { key: 'Home' });
        fireEvent.keyDown(separator, { key: 'ArrowRight' });
        expect(separator).toHaveAttribute('aria-valuenow', '30');
        expect(localStorage.getItem('claude_terminal_width')).toBe('30');
        expect(screen.getByTitle('Claude · İş & notlar? #1')).toBe(frame);
        view.unmount();
        renderPanel();
        expect(screen.getByRole('separator')).toHaveAttribute(
            'aria-valuenow',
            '30'
        );
    });

    it('shows the image picker only when uploads are enabled', () => {
        const view = renderPanel();
        expect(screen.queryByRole('button', { name: 'Add image' })).toBeNull();
        view.unmount();
        renderPanel(true, jest.fn(), true);
        const input = screen.getByLabelText('Select images');
        expect(input).toHaveAttribute('accept', 'image/*');
        expect(input).toHaveAttribute('multiple');
        const click = jest.spyOn(input, 'click');
        fireEvent.click(screen.getByRole('button', { name: 'Add image' }));
        expect(click).toHaveBeenCalled();
    });

    it('uploads a picked image and returns focus to the terminal', async () => {
        const originalFetch = global.fetch;
        global.fetch = jest.fn().mockResolvedValue({ ok: true, json: async () => ({ path: '/host/20261003-120000-00000007.png' }) });
        try {
            renderPanel(true, jest.fn(), true);
            const frame = screen.getByTitle('Claude · İş & notlar? #1') as HTMLIFrameElement;
            const term = {
                attachCustomKeyEventHandler: jest.fn(),
                hasSelection: jest.fn(), clearSelection: jest.fn(),
                paste: jest.fn(), focus: jest.fn(),
            };
            Object.assign(frame.contentWindow!, { term });
            fireEvent.load(frame);
            fireEvent.change(screen.getByLabelText('Select images'), {
                target: { files: [new File(['png'], 'picked.png', { type: 'image/png' })] },
            });
            await waitFor(() => expect(term.paste).toHaveBeenCalledWith('/host/20261003-120000-00000007.png '));
            expect(term.focus).toHaveBeenCalled();
            expect(screen.getByRole('status')).toHaveTextContent('Image added');
        } finally {
            global.fetch = originalFetch;
        }
    });
});
