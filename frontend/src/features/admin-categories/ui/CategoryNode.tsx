import type {Category} from "@/entities/category";
import styles from './CategoryNode.module.css';
import {Button} from "@/shared/ui";
interface Props { category: Category; selectedId?: number; onSelect: (id: number) => void }

export function CategoryNode({ category, selectedId, onSelect }: Props) {
    return (
        <li>
            <Button
                variant="ghost"
                className={styles.category}
                aria-current={category.id === selectedId ? 'true' : undefined}
                onClick={() => onSelect(category.id)}
            >
                {category.name}
            </Button>
            {category.children.length > 0 && (
                <ul className={styles.children}>
                    {category.children.map((child) => (
                        <CategoryNode key={child.id} category={child} selectedId={selectedId} onSelect={onSelect} />
                    ))}
                </ul>
            )}
        </li>
    );
}