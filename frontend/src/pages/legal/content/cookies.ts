import { CONTACT_EMAIL, type LegalDocument } from './types';

export const cookies: LegalDocument = {
  title: 'Cookie Policy',
  updated: '2026-12-04',
  sections: [
    {
      heading: '1. What cookies are',
      paragraphs: [
        'Cookies are small pieces of data that a website stores in your browser. They help the site remember who you are and how you use it.',
      ],
    },
    {
      heading: '2. Essential cookies',
      paragraphs: [
        'These cookies are required for the platform to work, so they are always on and do not need consent.',
      ],
      items: [
        'FutureMarket.Session: keeps you signed in. It is HTTP-only (not readable by scripts), sent only over HTTPS and only to our own site. It contains a random session key, not your personal data. The session lasts 30 minutes of inactivity, or up to 14 days if you choose “remember me”.',
      ],
    },
    {
      heading: '3. Non-essential cookies',
      paragraphs: [
        'With your consent we analyse how you use the platform (for example, which categories and products you view) to personalise recommendations and to improve the service.',
        'If you reject them, these cookies are not used. The platform still works, but recommendations are less personal.',
      ],
    },
    {
      heading: '4. Your choice',
      paragraphs: [
        'You choose when the cookie banner is first shown. Your choice is stored in your browser (local storage under the key “cookie-consent”). To change it, clear the site data in your browser settings and the banner will appear again.',
        'You can also block or delete cookies in your browser settings. Blocking essential cookies will prevent you from signing in.',
      ],
    },
    {
      heading: '5. Contact',
      paragraphs: [`Questions about cookies: ${CONTACT_EMAIL}.`],
    },
  ],
};
