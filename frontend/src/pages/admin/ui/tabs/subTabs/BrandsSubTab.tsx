import styles from "@/pages/admin/ui/tabs/Tabs.module.css";
import {Button, TextField} from "@/shared/ui";

export function BrandsSubTab() {
    return (
        <div className={styles.page}>
            <div className={styles.glance}>
                <div>
                    <h2 className={styles.title}>Brands</h2>
                    <p className={styles.subtitle}>Maintain brands used across marketplace products.</p>
                </div>
                <div>
                    <Button variant="primary" className={styles.glanceBtn}>+ Add brand</Button>
                </div>
            </div>

            <div className={styles.sorting}>
                <div className={styles.search}>
                    <TextField
                        label="Search brands"
                        id="search"
                    />
                </div>
            </div>
            <div className={styles.table}>

            </div>
        </div>
    )
}