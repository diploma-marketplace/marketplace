import { ProfileSection } from './ProfileSection';
import styles from "@/pages/profile/ui/sections/ContactsForm.module.css";
import {Button, TextField} from "@/shared/ui";
import {type ChangeEvent, type FormEvent, useState} from "react";
import {
  type PasswordValues,
  type PasswordErrors,
  emptyPasswordValues,
  validatePasswordChange
} from "@/features/profile/model/password.ts";
import {useChangePassword} from "@/features/profile/model/useChangePassword.ts";
import {mapPasswordError} from "@/features/profile/model/mapPasswordError.ts";

export function SecuritySection() {
  const [values, setValues] = useState<PasswordValues>(emptyPasswordValues)
  const [errors, setErrors] = useState<PasswordErrors>({})
  const [formError, setFormError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  const change = useChangePassword();

  const setField = (key: keyof PasswordValues) => (event: ChangeEvent<HTMLInputElement>) => {
    setValues((prev) => ({ ...prev, [key]: event.target.value }));
    setSaved(false);
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (change.isPending) return;

    const nextErrors = validatePasswordChange(values);
    setErrors(nextErrors);
    setFormError(null);
    setSaved(false);
    if(Object.keys(nextErrors).length > 0) return;

    change.mutate({currentPassword: values.currentPassword, newPassword: values.newPassword}, {
      onSuccess: () => {
        setValues(emptyPasswordValues);
        setSaved(true);
        setErrors({});
      },
      onError: (error) => {
        const mapped = mapPasswordError(error);
        setFormError(mapped);
        setSaved(false);
      }
    });
  }

  return (
    <ProfileSection title="Security">
      <form className={styles.form} onSubmit={handleSubmit} noValidate>
        <TextField
            label="Current password"
            visibleLabel
            name="currentPassword"
            type="password"
            autoComplete="current-password"
            value={values.currentPassword}
            onChange={setField('currentPassword')}
            error={errors.currentPassword}
        />
        <TextField
            label="New password"
            visibleLabel
            type="password"
            name="newPassword"
            autoComplete="new-password"
            value={values.newPassword}
            onChange={setField('newPassword')}
            error={errors.newPassword}
        />
        <TextField
            label="Confirm new password"
            visibleLabel
            type="password"
            name="confirmNewPassword"
            autoComplete="new-password"
            value={values.confirmNewPassword}
            onChange={setField('confirmNewPassword')}
            error={errors.confirmNewPassword}
        />
        {formError && (
            <p className={styles.formError} role="alert">
              {formError}
            </p>
        )}
        {saved && (
            <p className={styles.saved} role="status">
              Changes saved.
            </p>
        )}

        <div className={styles.actions}>
          <Button variant="primary" type="submit" disabled={change.isPending}>
            {change.isPending ? 'Saving…' : 'Save password'}
          </Button>
        </div>
      </form>
    </ProfileSection>
  );
}
