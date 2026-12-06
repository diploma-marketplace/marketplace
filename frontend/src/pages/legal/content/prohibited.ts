import { CONTACT_EMAIL, type LegalDocument } from './types';

export const prohibited: LegalDocument = {
  title: 'Prohibited Categories of Goods',
  updated: '2026-12-04',
  sections: [
    {
      heading: '1. General rule',
      paragraphs: [
        'It is forbidden to publish goods and services whose sale is prohibited or restricted by the law of Ukraine, or which violate the rights of third parties. Listings that break this rule are removed and the account may be blocked.',
      ],
    },
    {
      heading: '2. Prohibited goods',
      items: [
        'Weapons, ammunition, explosives and their components.',
        'Narcotic and psychotropic substances, precursors and drug paraphernalia.',
        'Prescription medicines, medical devices that require a licence, and dietary supplements with false health claims.',
        'Tobacco, alcohol and nicotine products sold without the required licence, and any sale to minors.',
        'Counterfeit goods and goods that infringe copyright, trademarks or other intellectual property.',
        'Stolen goods and goods of unknown origin.',
        'Personal data, databases, hacking tools, and fake or forged documents.',
        'Human organs, tissues and body parts, and live wild animals under protection.',
        'Items that promote violence, hatred, terrorism or aggression against Ukraine.',
        'Adult content and services.',
        'Gambling services, lottery tickets and financial pyramids.',
      ],
    },
    {
      heading: '3. Restricted goods',
      paragraphs: [
        'Some goods may be sold only by verified sellers, with the required licence or documents, or after additional moderation (for example, certain electronics, food and goods for children). Ask us before publishing if you are not sure.',
      ],
    },
    {
      heading: '4. Reporting',
      paragraphs: [
        'If you see a listing that breaks these rules, use the “Report” action on the listing, or write to ' +
          `${CONTACT_EMAIL}. Moderators review every report.`,
      ],
    },
  ],
};
