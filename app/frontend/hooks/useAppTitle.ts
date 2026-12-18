import { useEffect, useState } from 'react';
import { fetchProfile } from '../utils/profileService';

export const useAppTitle = () => {
    const [title, setTitle] = useState('mrekinci');
    useEffect(() => {
        let active = true;
        let updated = false;
        const apply = (value?: string | null) => {
            const name = value?.trim() || 'mrekinci';
            setTitle(name);
            document.title = name;
        };
        const onUpdate = (event: Event) => {
            updated = true;
            apply((event as CustomEvent<string | null>).detail);
        };
        window.addEventListener('appTitleUpdated', onUpdate);
        fetchProfile()
            .then((profile) => {
                if (active && !updated) apply(profile.app_title);
            })
            .catch(() => {});
        return () => {
            active = false;
            window.removeEventListener('appTitleUpdated', onUpdate);
            document.title = 'mrekinci';
        };
    }, []);
    return title;
};
