import {ErrorLayout} from "@/pages/errors/ui/ErrorLayout.tsx";
import {NotFoundIcon} from "@/shared/assets/icons/NotFoundIcon.tsx";

export const NotFoundPage = () => (
    <ErrorLayout
        icon={<NotFoundIcon />}
        code="404"
        title="Page Not Found"
        mainAction={{label: 'Back to Home', to: "/"}}
        secondaryAction={{label: 'To Catalog', to: '/catalog'}}
    />
)