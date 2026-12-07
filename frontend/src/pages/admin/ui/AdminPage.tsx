import styles from './AdminPage.module.css'
import {Button} from "@/shared/ui";
import {useNavigate} from "react-router-dom";

export function AdminPage() {
    //const tabs = ['overview', 'products', 'categories', 'users', 'verifications', 'reports']
    const navigate = useNavigate();

    return (
        <div className={styles.page}>
            <div className={styles.titleContainer}>
                <h1 className={styles.title}>Admin Panel</h1>
                <p className={styles.subtitle}>Manage the marketplace.</p>
            </div>

            <div className={styles.glance}>
                <div>
                    <h2 className={styles.title}>Marketplace at a glance</h2>
                    <p className={styles.subtitle}>A clear view of today's activity</p>
                </div>
                <div>
                    <Button variant="primary" className={styles.glanceBtn} onClick={() => navigate('/catalog')}>View products</Button>
                </div>
            </div>
        </div>
    )
}