import type {Category} from "@/entities/category";
import styles from './CategoryNode.module.css'

export function CategoryNode({category}: {category: Category}) {
    return (
        <li className={styles.category}>
            {category.name}
            {category.children.length > 0 && (
                <ul className={styles.categories}>
                    {category.children.map((subcategory: Category) => {
                        return(
                            <li key={subcategory.id} className={styles.category}>
                                {subcategory.name}
                            </li>
                        )
                    }
                    )}
                </ul>
            )}
        </li>
    )
}