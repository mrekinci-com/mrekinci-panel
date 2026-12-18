import { act, fireEvent, renderHook } from '@testing-library/react';
import { useClaudeProjectRefresh } from '../useClaudeProjectRefresh';
import { fetchProjectBySlug } from '../../../utils/projectsService';
import { Project } from '../../../entities/Project';

jest.mock('../../../utils/projectsService', () => ({
    fetchProjectBySlug: jest.fn(),
}));

const fetchProject = fetchProjectBySlug as jest.MockedFunction<
    typeof fetchProjectBySlug
>;

const data = { id: 1, uid: 'project123', name: 'Project' } as Project;

describe('Claude project refresh', () => {
    beforeEach(() => {
        jest.useFakeTimers();
        fetchProject.mockReset();
        fetchProject.mockResolvedValue(data);
    });

    afterEach(() => {
        document.body.innerHTML = '';
        jest.useRealTimers();
    });

    const tick = async () => {
        await act(async () => {
            jest.advanceTimersByTime(10000);
        });
    };

    it('skips a blurred next-action draft and resumes after it is cleared', async () => {
        const input = document.createElement('input');
        input.setAttribute('data-next-action-draft', '');
        document.body.appendChild(input);
        input.value = 'Call the team';
        const apply = jest.fn();
        renderHook(() =>
            useClaudeProjectRefresh(true, 'project123', false, apply)
        );
        await tick();
        expect(fetchProject).not.toHaveBeenCalled();
        expect(input.value).toBe('Call the team');
        input.value = '';
        await tick();
        expect(fetchProject).toHaveBeenCalledTimes(1);
        expect(apply).toHaveBeenCalledWith(data);
    });

    it.each(['input', 'textarea', 'contenteditable'])(
        'skips while the user focuses %s outside the iframe',
        async (kind) => {
            const editor = document.createElement(
                kind === 'contenteditable' ? 'div' : kind
            );
            if (kind === 'contenteditable') {
                editor.setAttribute('contenteditable', 'true');
                editor.tabIndex = 0;
            }
            document.body.appendChild(editor);
            editor.focus();
            renderHook(() =>
                useClaudeProjectRefresh(true, 'project123', false, jest.fn())
            );
            await tick();
            expect(fetchProject).not.toHaveBeenCalled();
        }
    );

    it('discards a pending response when the user starts editing', async () => {
        let resolve!: (project: Project) => void;
        fetchProject.mockReturnValue(
            new Promise((done) => {
                resolve = done;
            })
        );
        const apply = jest.fn();
        renderHook(() =>
            useClaudeProjectRefresh(true, 'project123', false, apply)
        );
        await tick();
        expect(fetchProject).toHaveBeenCalledTimes(1);
        const input = document.createElement('input');
        document.body.appendChild(input);
        fireEvent.input(input, { target: { value: 'New draft' } });
        await act(async () => resolve(data));
        expect(apply).not.toHaveBeenCalled();
    });

    it('preserves modal, hidden-tab and closed-panel guards', async () => {
        const apply = jest.fn();
        const hook = renderHook(
            ({ enabled, editing }) =>
                useClaudeProjectRefresh(enabled, 'project123', editing, apply),
            { initialProps: { enabled: true, editing: true } }
        );
        await tick();
        hook.rerender({ enabled: true, editing: false });
        const modal = document.createElement('div');
        modal.setAttribute('data-testid', 'task-modal');
        document.body.appendChild(modal);
        await tick();
        modal.remove();
        const hidden = jest
            .spyOn(document, 'hidden', 'get')
            .mockReturnValue(true);
        fireEvent(document, new Event('visibilitychange'));
        await tick();
        hidden.mockRestore();
        fireEvent(document, new Event('visibilitychange'));
        hook.rerender({ enabled: false, editing: false });
        await tick();
        expect(fetchProject).not.toHaveBeenCalled();
    });
});
