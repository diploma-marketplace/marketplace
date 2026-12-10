import styles from './AdminPage.module.css'
import {type TabItem, TabPanel, Tabs} from "@/shared/ui";
import {CategoriesTab, OverviewTab, ProductsTab, ReportsTab, UsersTab, VerificationsTab} from "@/pages/admin/ui/tabs";
import type {ComponentType} from "react";
import {useSearchParams} from "react-router-dom";

type TabId = 'overview' | 'products' | 'categories' | 'users' | 'verifications' | 'reports';

const TAB_ITEMS: TabItem<TabId>[] = [
    { id: 'overview', label: 'Overview' },
    { id: 'products', label: 'Products' },
    { id: 'categories', label: 'Categories' },
    { id: 'users', label: 'Users' },
    { id: 'verifications', label: 'Verifications' },
    { id: 'reports', label: 'Reports' },
];

const TAB_COMPONENTS: Record<TabId, ComponentType> = {
    overview: OverviewTab,
    products: ProductsTab,
    categories: CategoriesTab,
    users: UsersTab,
    verifications: VerificationsTab,
    reports: ReportsTab,
};

function isTabId(value: string | null): value is TabId {
    return TAB_ITEMS.some((item) => item.id === value);
}

export function AdminPage() {
    const [searchParams, setSearchParams] = useSearchParams();

    const tabParam = searchParams.get('tab');
    const activeTab: TabId = isTabId(tabParam) ? tabParam : 'overview';
    const ActiveTab = TAB_COMPONENTS[activeTab];

    return (
        <div className={styles.page}>
            <div className={styles.titleContainer}>
                <h1 className={styles.title}>Admin Panel</h1>
                <p className={styles.subtitle}>Manage the marketplace.</p>
            </div>

            <Tabs
                idPrefix="admin"
                label="Admin sections"
                items={TAB_ITEMS}
                value={activeTab}
                onChange={(id) => setSearchParams({tab: id}, {replace: true})}
            />

            <TabPanel idPrefix="admin" id={activeTab}>
                <ActiveTab/>
            </TabPanel>
        </div>
    )
}