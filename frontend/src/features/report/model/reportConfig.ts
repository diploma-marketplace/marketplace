import type { ReportApiTarget } from '@/entities/report/api/reportsApi';

interface ReportConfig {
    title: string;
    reasons: string[];
    detailsLabel: string;
    placeholder: string;
    maxLength: number;
    note: string;
}

export const REPORT_CONFIG: Record<ReportApiTarget, ReportConfig> = {
    Product: {
        title: 'Report Product',
        reasons: ['Prohibited or counterfeit item', 'Misleading description or wrong specs',
            'Incorrect price or fake discount', 'Suspected fraud / scam', 'Other'],
        detailsLabel: 'Description (optional)',
        placeholder: 'Tell us more about the issue',
        maxLength: 500,
        note: 'Our moderators will review your report.',
    },
    Review: {
        title: 'Report Review',
        reasons: ['Spam, ads, or irrelevant links', 'Offensive language, hate speech, or personal attacks',
            'Fake or misleading review / conflict of interest', 'Review about wrong product or unrelated service', 'Other'],
        detailsLabel: 'Details (optional)',
        placeholder: 'Add a brief comment',
        maxLength: 300,
        note: 'Moderators will check this review against Future Market’s rules.',
    },
    User: {
        title: 'Report Seller',
        reasons: ['Fraudulent behavior or non-delivery', 'Rude, abusive, or harassing communication',
            'Spam or off-platform solicitation', 'Impersonation or policy violation', 'Other'],
        detailsLabel: 'Details (optional)',
        placeholder: 'Tell us what happened',
        maxLength: 500,
        note: 'Moderators review the seller’s account and relevant chats or orders. No file uploads are needed.',
    },
};