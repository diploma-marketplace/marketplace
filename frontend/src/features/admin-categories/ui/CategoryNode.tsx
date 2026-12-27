import type {Category} from "@/entities/category";
import styles from './CategoryNode.module.css';
import {Button} from "@/shared/ui";
interface Props {
    category: Category;
    selectedId?: number;
    onSelect: (id: number) => void;
    onDelete: (category: Category) => void;
}
export function CategoryNode({ category, selectedId, onSelect, onDelete}: Props) {
    return (
        <li>
            <div className={styles.node}>
                <Button
                    variant="ghost"
                    className={styles.category}
                    aria-current={category.id === selectedId ? 'true' : undefined}
                    onClick={() => onSelect(category.id)}
                >
                    {category.name}
                </Button>
                <Button variant="ghost" onClick={() => onDelete(category)}>x</Button>
            </div>
            {category.children.length > 0 && (
                <ul className={styles.children}>
                    {category.children.map((child) => (
                        <CategoryNode key={child.id} category={child} selectedId={selectedId} onSelect={onSelect} onDelete={onDelete}/>
                    ))}
                </ul>
            )}
        </li>
    );
}