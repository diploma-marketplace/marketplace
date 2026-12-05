import { Link } from 'react-router-dom';
import { Button } from '@/shared/ui';
import { useCookieConsent } from '@/features/cookie-consent';
import styles from './CookieBanner.module.css';

export function CookieBanner() {
  const { consent, accept, reject } = useCookieConsent();

  if (consent !== null) return null;

  return (
    <section className={styles.banner} aria-label="Cookie consent">
      <p className={styles.text}>
        We use essential cookies to keep you signed in. With your consent we also use cookies to
        analyse activity and improve recommendations. Read our{' '}
        <Link to="/cookies" className={styles.link}>
          Cookie Policy
        </Link>
        .
      </p>
      <div className={styles.actions}>
        <Button variant="secondary" onClick={reject}>
          Reject non-essential
        </Button>
        <Button variant="primary" onClick={accept}>
          Accept all
        </Button>
      </div>
    </section>
  );
}
