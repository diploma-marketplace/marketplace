import { CONTACT_EMAIL, OPERATOR_NAME, type LegalDocument } from './types';

export const privacy: LegalDocument = {
  title: 'Privacy Policy',
  updated: '2026-12-04',
  sections: [
    {
      heading: '1. Who we are',
      paragraphs: [
        `${OPERATOR_NAME} (“we”) is the controller of the personal data processed through this platform. Contact: ${CONTACT_EMAIL}.`,
      ],
    },
    {
      heading: '2. Data we collect',
      items: [
        'Account data: email, full name or nickname, password (stored only as a salted hash), phone number, avatar, preferred language and theme.',
        'Seller data: company or business name, address, website, social links, tax code (RNOKPP or EDRPOU), bank account (IBAN) and verification status.',
        'Marketplace activity: listings, cart, wishlist, orders, delivery details, reviews, messages and reports.',
        'Technical data: session information (IP address and browser type) and, with your consent, data about your browsing behaviour.',
      ],
    },
    {
      heading: '3. Why we use it',
      items: [
        'To create and secure your account and to sign you in.',
        'To process orders, deliveries and communication between buyers and sellers.',
        'To verify sellers and to moderate content and prevent abuse.',
        'To improve recommendations and the service, only if you accept analytics cookies.',
      ],
    },
    {
      heading: '4. What is public',
      paragraphs: [
        'On your public seller profile other users can see: avatar, name or nickname, rating, seller status (FOP or company name), contact email and phone, social links, website and your active listings.',
        'Tax code, bank account, address for returns and your orders are never shown publicly.',
      ],
    },
    {
      heading: '5. Payments',
      paragraphs: [
        'Payment works in test mode. We do not collect or store bank card numbers.',
      ],
    },
    {
      heading: '6. Sharing',
      paragraphs: [
        'We share the data necessary to fulfil an order with the seller and delivery services. We do not sell personal data. We may disclose data when required by law.',
      ],
    },
    {
      heading: '7. Storage and security',
      paragraphs: [
        'Data is stored in a managed database that is not accessible from the internet; connections are encrypted. Access is limited by role. Sessions have a limited lifetime.',
        'We keep data while your account is active and as long as the law requires. When you deactivate your account, your listings are removed from the catalogue.',
      ],
    },
    {
      heading: '8. Your rights',
      items: [
        'View and edit your data in your profile.',
        'Ask us to delete your data or restrict its processing.',
        'Withdraw your consent to non-essential cookies at any time.',
        `To exercise your rights, write to ${CONTACT_EMAIL}.`,
      ],
    },
    {
      heading: '9. Changes',
      paragraphs: [
        'We may update this policy. The date of the latest update is shown at the top of this page.',
      ],
    },
  ],
};