export interface Category {
  id: number;
  parentId?: number;
  name: string;
  slug: string;
  children: Category[];
}

export interface CategoryInput{
  parentId?: number | null;
  name: string;
  slug: string;
}

export type AttributeDataType = 'Text' | 'Number' | 'Boolean' | 'Select';

export interface CategoryAttribute {
  id: number;
  name: string;
  unit: string | null;
  dataType: AttributeDataType;
  isRequired: boolean;
  isFilterable: boolean;
  isComparable: boolean;
  allowedValues: string[];
}

export interface AttributeInput {
  id?: number;
  name: string;
  unit: string | null;
  dataType: AttributeDataType;
  allowedValues: string[];
  isFilterable: boolean;
  isComparable: boolean;
  isRequired: boolean;
}