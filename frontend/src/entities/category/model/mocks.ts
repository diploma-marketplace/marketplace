import type { Category } from './types';

export const mockCategories: Category[] = [
  {
    id: 1, name: 'Electronics', slug: 'electronics',
    children: [
      {
        id: 8, parentId: 1, name: 'Audio', slug: 'audio',
        children: [
          { id: 10, parentId: 8, name: 'Headphones', slug: 'headphones', children: [] },
          { id: 11, parentId: 8, name: 'Speakers', slug: 'speakers', children: [] },
        ],
      },
      { id: 9, parentId: 1, name: 'Computers', slug: 'computers', children: [] },
    ],
  },
  { id: 2, name: 'Appliances', slug: 'appliances', children: [] },
  { id: 3, name: 'Fashion', slug: 'fashion', children: [] },
  { id: 4, name: 'Home & Garden', slug: 'home_garden', children: [] },
  { id: 5, name: 'Sports', slug: 'sports', children: [] },
  { id: 6, name: 'Kids', slug: 'kids', children: [] },
  { id: 7, name: 'Auto', slug: 'auto', children: [] },
];
