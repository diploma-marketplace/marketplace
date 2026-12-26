import type { AdminUser } from './types';

export const mockUsers: AdminUser[] = [
    { id: 1, email: 'olivia.b@example.com', fullName: 'Olivia Bennett', companyName: null, role: 'User', accountStatus: 'Active', verificationStatus: 'Approved', activeListingsCount: 24, createdAt: '2025-05-12T09:14:00Z' },
    { id: 2, email: 'daniel.r@example.com', fullName: 'Daniel Reed', companyName: null, role: 'User', accountStatus: 'Active', verificationStatus: 'Pending', activeListingsCount: 8, createdAt: '2025-05-10T14:02:00Z' },
    { id: 3, email: 'emma.w@example.com', fullName: 'Emma Wilson', companyName: null, role: 'User', accountStatus: 'Active', verificationStatus: 'NotSubmitted', activeListingsCount: 0, createdAt: '2025-05-08T11:40:00Z' },
    { id: 4, email: 'james.p@example.com', fullName: 'James Parker', companyName: null, role: 'User', accountStatus: 'TemporarilyBlocked', verificationStatus: 'Approved', activeListingsCount: 16, createdAt: '2025-04-28T16:25:00Z' },
    { id: 5, email: 'sophie.m@example.com', fullName: 'Sophie Miller', companyName: null, role: 'Admin', accountStatus: 'Active', verificationStatus: 'Approved', activeListingsCount: 0, createdAt: '2025-04-14T08:00:00Z' },
    { id: 6, email: 'noah.c@example.com', fullName: 'Noah Carter', companyName: null, role: 'User', accountStatus: 'Deactivated', verificationStatus: 'NotSubmitted', activeListingsCount: 0, createdAt: '2025-04-02T19:33:00Z' },

    { id: 7, email: 'sales@techhub.example.com', fullName: 'Liam Foster', companyName: 'TechHub LLC', role: 'Company', accountStatus: 'Active', verificationStatus: 'Approved', activeListingsCount: 142, createdAt: '2025-03-29T10:10:00Z' },
    { id: 8, email: 'ava.t@example.com', fullName: 'Ava Thompson', companyName: null, role: 'User', accountStatus: 'PendingContactVerification', verificationStatus: 'NotSubmitted', activeListingsCount: 0, createdAt: '2025-03-25T13:47:00Z' },
    { id: 9, email: 'info@greenwear.example.com', fullName: 'Mia Collins', companyName: 'GreenWear Ltd', role: 'Company', accountStatus: 'Active', verificationStatus: 'Pending', activeListingsCount: 12, createdAt: '2025-03-18T09:05:00Z' },
    { id: 10, email: 'lucas.h@example.com', fullName: 'Lucas Hayes', companyName: null, role: 'User', accountStatus: 'PermanentlyBlocked', verificationStatus: 'Rejected', activeListingsCount: 0, createdAt: '2025-03-11T17:20:00Z' },
    { id: 11, email: 'chloe.d@example.com', fullName: 'Chloe Davis', companyName: null, role: 'User', accountStatus: 'Active', verificationStatus: 'Approved', activeListingsCount: 57, createdAt: '2025-03-02T12:00:00Z' },
    { id: 12, email: 'ethan.w@example.com', fullName: 'Ethan Walker', companyName: null, role: 'User', accountStatus: 'Active', verificationStatus: 'NotSubmitted', activeListingsCount: 0, createdAt: '2025-02-24T15:30:00Z' },

    { id: 13, email: 'contact@homeandgarden.example.com', fullName: 'Grace Morgan', companyName: 'Home & Garden Co', role: 'Company', accountStatus: 'TemporarilyBlocked', verificationStatus: 'Approved', activeListingsCount: 63, createdAt: '2025-02-17T08:45:00Z' },
    { id: 14, email: 'henry.b@example.com', fullName: 'Henry Brooks', companyName: null, role: 'User', accountStatus: 'Active', verificationStatus: 'Rejected', activeListingsCount: 3, createdAt: '2025-02-09T11:11:00Z' },
    { id: 15, email: 'isabella.k@example.com', fullName: 'Isabella Kim', companyName: null, role: 'Admin', accountStatus: 'Active', verificationStatus: 'Approved', activeListingsCount: 0, createdAt: '2025-01-30T09:00:00Z' },
    { id: 16, email: 'jack.s@example.com', fullName: 'Jack Sullivan', companyName: null, role: 'User', accountStatus: 'Deactivated', verificationStatus: 'Approved', activeListingsCount: 0, createdAt: '2025-01-21T18:15:00Z' },
    { id: 17, email: 'hello@pixelforge.example.com', fullName: 'Zoe Bennett', companyName: 'PixelForge Studio', role: 'Company', accountStatus: 'Active', verificationStatus: 'Approved', activeListingsCount: 89, createdAt: '2025-01-12T10:30:00Z' },
    { id: 18, email: 'oliver.g@example.com', fullName: 'Oliver Grant', companyName: null, role: 'User', accountStatus: 'Active', verificationStatus: 'Pending', activeListingsCount: 5, createdAt: '2025-01-05T14:50:00Z' },
];