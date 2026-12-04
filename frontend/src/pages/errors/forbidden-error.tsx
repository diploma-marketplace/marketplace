import {useAuth, useAuthModal} from "@/features/auth";
import {ErrorLayout} from "@/pages/errors/ui/ErrorLayout.tsx";
import {ForbiddenIcon} from "@/shared/assets/icons/ForbiddenIcon.tsx";

export const ForbiddenPage = () => {
    const {status} = useAuth();
    const {openLogin} = useAuthModal();

    return (
        <ErrorLayout
            icon={<ForbiddenIcon />}
            code="403"
            title="Access denied"
            mainAction={{ label: 'Back to home', to: '/' }}
            secondaryAction={status === 'authenticated' ? undefined : { label: 'Log in', onClick: openLogin }}
        />
    );
};