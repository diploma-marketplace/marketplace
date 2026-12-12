import styles from './Tabs.module.css'
import {type TabItem, TabPanel, Tabs} from "@/shared/ui";
import type {ComponentType} from "react";
import {CategoriesSubTab, BrandsSubTab} from "@/pages/admin/ui/tabs/subTabs";
import {useSearchParams} from "react-router-dom";

type TabId = 'categories' | 'brands';

const TAB_ITEMS: TabItem<TabId>[] = [
    { id: 'categories', label: 'Categories' },
    { id: 'brands', label: 'Brands' },
];

const TAB_COMPONENTS: Record<TabId, ComponentType> = {
    categories: CategoriesSubTab,
    brands: BrandsSubTab,
}

function isTabId(value: string | null): value is TabId {
    return TAB_ITEMS.some((item) => item.id === value);
}

const SUB_TAB_PARAM = 'section';

export function CategoriesTab() {
    const [searchParams, setSearchParams] = useSearchParams();

    const tabParam = searchParams.get(SUB_TAB_PARAM);
    const activeTab: TabId = isTabId(tabParam) ? tabParam : 'categories';
    const ActiveTab = TAB_COMPONENTS[activeTab];

    const handleChange = (id: TabId) => {
        setSearchParams((prev) => {
            const next = new URLSearchParams(prev);
            next.set(SUB_TAB_PARAM, id);
            return next;
        }, {replace: true});
    }

    return (
        <div className={styles.page}>
            <Tabs
                idPrefix="admin/categories"
                label="Admin/categories subsections"
                items={TAB_ITEMS}
                value={activeTab}
                onChange={handleChange}
            />

            <TabPanel idPrefix="admin" id={activeTab}>
                <ActiveTab/>
            </TabPanel>
        </div>
    );
}