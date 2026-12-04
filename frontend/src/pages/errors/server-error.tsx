import {ErrorLayout} from "@/pages/errors/ui/ErrorLayout.tsx";

export const ServerErrorPage = ({ onRetry }: { onRetry?: () => void }) => (
    <ErrorLayout
        code="500"
        title="Something went wrong"
        mainAction={{ label: 'Try again', onClick: onRetry ?? (() => window.location.reload()) }}
        secondaryAction={{ label: 'Back to home', to: '/' }}
    />
);