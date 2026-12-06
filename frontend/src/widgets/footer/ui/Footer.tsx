import { Link } from 'react-router-dom';
import styles from './Footer.module.css';
import { Container } from '@/shared/ui';

const LEGAL_LINKS = [
  { to: '/terms', label: 'Terms of Use' },
  { to: '/privacy', label: 'Privacy Policy' },
  { to: '/cookies', label: 'Cookie Policy' },
  { to: '/prohibited-items', label: 'Prohibited items' },
];

export function Footer() {
  return (
    <footer className={styles.footer}>
      <Container className={styles.inner}>
        <nav aria-label="Legal">
          <ul className={styles.links}>
            {LEGAL_LINKS.map((link) => (
              <li key={link.to}>
                <Link to={link.to} className={styles.link}>
                  {link.label}
                </Link>
              </li>
            ))}
          </ul>
        </nav>
        <p className={styles.text}>© {new Date().getFullYear()} Future Market</p>
      </Container>
    </footer>
  );
}
