import { ProfileSection } from './ProfileSection';
import {Button, ConfirmDialog} from "@/shared/ui";
import {deactivateMe} from "@/entities/users";
import {useState} from "react";
import {useAuth} from "@/features/auth";
import {useNavigate} from "react-router-dom";
import {useMutation} from "@tanstack/react-query";

export function DangerZoneSection() {
    const [open, setOpen] = useState(false);
    const { logout } = useAuth();
    const navigate = useNavigate();

    const { mutate, isPending, error, reset } = useMutation({
        mutationFn: deactivateMe,
        onSuccess: async () => {
            navigate('/');
            await logout().catch(() => {});
        },
    });

    const close = () => {
        setOpen(false);
        reset();
    };

  return (
    <ProfileSection title="Danger zone">
      <Button variant="danger" onClick={() => setOpen(true)}>
          Deactivate account
      </Button>
        <ConfirmDialog
            open={open}
            title="Deactivate account?"
            description="You will be logged out and your account will be deactivated."
            confirmLabel="Deactivate"
            cancelLabel="Cancel"
            tone="danger"
            isPending={isPending}
            error={error?.message}
            onConfirm={() => mutate()}
            onClose={close}
        />
    </ProfileSection>
  );
}
