export interface LegalSection {
  heading: string;
  paragraphs?: string[];
  items?: string[];
}

export interface LegalDocument {
  title: string;
  updated: string;
  sections: LegalSection[];
}

export const DRAFT_NOTICE =
  'Draft. This text is a working version and must be reviewed by a lawyer before publication.';

export const CONTACT_EMAIL = 'support@futuremarket.example';
export const OPERATOR_NAME = 'Future Market';
