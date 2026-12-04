import { isRouteErrorResponse, useRouteError } from 'react-router-dom';
import { ApiError } from '@/shared/api';
import { NotFoundPage } from './not-found';
import { ForbiddenPage } from './forbidden-error';
import { ServerErrorPage } from './server-error';

function getStatus(error: unknown) {
    if (isRouteErrorResponse(error)) return error.status;
    if (error instanceof ApiError) return error.status;
    return undefined;
}

export function ErrorPage() {
    const status = getStatus(useRouteError());

    if (status === 404) return <NotFoundPage />;
    if (status === 403) return <ForbiddenPage />;
    return <ServerErrorPage />;
}