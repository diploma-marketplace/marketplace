import { cookies, privacy, prohibited, terms } from '../content';
import { LegalPage } from './LegalPage';

export function TermsPage() {
  return <LegalPage document={terms} />;
}

export function PrivacyPage() {
  return <LegalPage document={privacy} />;
}

export function CookiesPage() {
  return <LegalPage document={cookies} />;
}

export function ProhibitedItemsPage() {
  return <LegalPage document={prohibited} />;
}
