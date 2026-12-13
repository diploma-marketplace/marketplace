export interface Category {
  id: number;
  parentId?: number;
  name: string;
  slug: string;
  children: Category[];
}

export interface CategoryInput{
  parentId?: number;
  name: string;
  slug: string;
}