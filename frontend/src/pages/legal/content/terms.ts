import { CONTACT_EMAIL, OPERATOR_NAME, type LegalDocument } from './types';

export const terms: LegalDocument = {
  title: 'Terms of Use',
  updated: '2026-12-04',
  sections: [
    {
      heading: '1. About the platform',
      paragraphs: [
        `${OPERATOR_NAME} is an online marketplace where buyers can purchase new and used goods from the marketplace itself and from third-party sellers: private individuals, sole proprietors (FOP) and companies.`,
        'By creating an account or using the platform you agree to these Terms. If you do not agree, please do not use the platform.',
      ],
    },
    {
      heading: '2. Accounts and roles',
      items: [
        'User: a buyer who may also sell goods within the listing limit set by the platform.',
        'Sole proprietor (FOP): a User who has submitted a tax code (RNOKPP) for verification to raise the listing limit and receive the “Verified seller” status.',
        'Company: a legal entity that acts only as a seller, cannot buy on behalf of the company, and must be verified by a moderator before publishing goods.',
        'Administration: the platform team that moderates content, manages users and publishes goods on behalf of the marketplace.',
      ],
    },
    {
      heading: '3. Your responsibilities',
      items: [
        'Provide accurate registration and contact details and keep your password secret.',
        'You are responsible for all actions made under your account.',
        'Do not buy your own goods or manipulate reviews and ratings.',
        'Do not publish goods from the list of prohibited categories.',
      ],
    },
    {
      heading: '4. Sellers',
      paragraphs: [
        'Sellers are responsible for the accuracy of descriptions, specifications, prices, condition (new or used) and availability of their goods, and for fulfilling orders.',
        'The number of active listings is limited. The limit depends on the account type and verification status and may be changed by the platform.',
      ],
    },
    {
      heading: '5. Orders and payment',
      paragraphs: [
        'Orders pass through the statuses: created, paid, confirmed by the seller, shipped, delivered and completed. Cancellation and return are also possible.',
        'At this stage payment works in test mode only. No real payments are made and no bank card data is stored.',
      ],
    },
    {
      heading: '6. Reviews',
      paragraphs: [
        'Only buyers who purchased a product or bought from a seller may review them. Reviews must be honest and must not contain insults, personal data or advertising. We may remove reviews that break these rules.',
      ],
    },
    {
      heading: '7. Moderation and blocking',
      paragraphs: [
        'The administration may hide or remove listings and reviews, and temporarily or permanently block accounts that violate these Terms or the law. Critical administrative actions are recorded in an audit log.',
        'You can deactivate your account at any time in your profile.',
      ],
    },
    {
      heading: '8. Liability',
      paragraphs: [
        'The platform provides tools for communication between buyers and sellers. To the extent permitted by law, the platform is not a party to sale agreements between buyers and third-party sellers and is not liable for their content or performance.',
      ],
    },
    {
      heading: '9. Changes and contact',
      paragraphs: [
        'We may update these Terms. The date of the latest update is shown at the top of this page.',
        `Questions: ${CONTACT_EMAIL}.`,
      ],
    },
  ],
};
