import { useState, type ReactNode } from 'react';
import { useAuth, useAuthModal } from '@/features/auth';
import { Button } from '@/shared/ui';
import type { ReportApiTarget } from '@/entities/report/api/reportsApi';
import { ReportDialog } from './ReportDialog';

interface Props { type: ReportApiTarget; targetId: number; preview: ReactNode }

export function ReportButton({ type, targetId, preview }: Props) {
    const { status } = useAuth();
    const { openLogin } = useAuthModal();
    const [open, setOpen] = useState(false);

    const handleClick = () => {
        if (status === 'anonymous') openLogin();
        else if (status === 'authenticated') setOpen(true);
    };

    return (
        <>
            <Button variant="report" onClick={handleClick}>Report</Button>
            {open && <ReportDialog type={type} targetId={targetId} preview={preview}
                                   onClose={() => setOpen(false)} />}
        </>
    );
}