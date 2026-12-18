export interface User {
    uid: string;
    email: string;
    app_title?: string | null;
    name?: string;
    surname?: string;
    language: string;
    appearance: string;
    timezone: string;
    avatarUrl?: string;
    is_admin?: boolean;
}
