import { ProfileSection } from './ProfileSection';
import { usePreferences } from '@/app/providers/preferences/usePreferences';
import styles from "./ProfilePreferences.module.css";
import {useTranslation} from "react-i18next";

export function PreferencesSection() {
    const { t } = useTranslation();
    const { language, setLanguage, theme, setTheme } = usePreferences();

  return (
    <ProfileSection title="Preferences">
        <div className={styles.preferences}>
            <label className={styles.preferenceControl}>
              <span>
                {t('preferences.language')}:
              </span>
                <select
                    value={language}
                    onChange={(event) =>
                        setLanguage(event.target.value as 'uk' | 'en')
                    }
                    aria-label={t('preferences.language')}
                >
                    <option value="uk">UA</option>
                    <option value="en">EN</option>
                </select>
            </label>
            <label className={styles.preferenceControl}>
              <span>
                {t('preferences.theme')}:
              </span>
                <select
                    value={theme}
                    onChange={(event) =>
                        setTheme(event.target.value as 'light' | 'dark' | 'system')
                    }
                    aria-label={t('preferences.theme')}
                >
                    <option value="light">Light</option>
                    <option value="dark">Dark</option>
                    <option value="system">System</option>
                </select>
            </label>
        </div>
    </ProfileSection>
  );
}
