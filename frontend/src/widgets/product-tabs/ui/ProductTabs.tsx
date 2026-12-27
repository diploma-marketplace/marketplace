import { useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import type { ProductPageDetails } from '@/entities/product';
import { TabPanel, Tabs, type TabItem } from '@/shared/ui';
import styles from './ProductTabs.module.css';

const TAB_IDS = ['description', 'specs', 'reviews', 'seller'] as const;
type TabId = (typeof TAB_IDS)[number];

const SELLER_LABEL = {
  marketplace: 'Future Market',
  company: 'Company',
  fop: 'Private seller',
} as const;

function readHash(): TabId {
  const hash = window.location.hash.slice(1);
  return (TAB_IDS as readonly string[]).includes(hash) ? (hash as TabId) : 'description';
}

export function ProductTabs({ product }: { product: ProductPageDetails }) {
  const [tab, setTab] = useState<TabId>(readHash);

  const select = (id: TabId) => {
    setTab(id);
    window.history.replaceState(null, '', `#${id}`);
  };

  const items: TabItem<TabId>[] = [
    { id: 'description', label: 'Description' },
    { id: 'specs', label: 'Specifications' },
    { id: 'reviews', label: `Reviews (${product.reviewsCount})` },
    { id: 'seller', label: 'Seller' },
  ];

  const content: Record<TabId, ReactNode> = {
    description: product.description ? (
      <p className={styles.text}>{product.description}</p>
    ) : (
      <p className={styles.empty}>The seller has not added a description.</p>
    ),
    specs:
      product.specifications.length > 0 ? (
        <dl className={styles.specs}>
          {product.specifications.map((spec) => (
            <div key={spec.attributeId} className={styles.specRow}>
              <dt>{spec.name}</dt>
              <dd>{spec.unit ? `${spec.value} ${spec.unit}` : spec.value}</dd>
            </div>
          ))}
        </dl>
      ) : (
        <p className={styles.empty}>No specifications for this product.</p>
      ),
    reviews: (
      <div>
        <p className={styles.text}>
          <span aria-hidden="true">★</span> {product.rating.toFixed(1)} · {product.reviewsCount}{' '}
          reviews
        </p>
        {/* TODO chunk 6: GET /api/reviews/product/{id} with pagination, empty/error states */}
        <p className={styles.empty}>Reviews will appear here.</p>
      </div>
    ),
    seller: (
      <div className={styles.seller}>
        <p className={styles.sellerName}>{product.seller.displayName}</p>
        <p className={styles.text}>
          {SELLER_LABEL[product.seller.sellerType]}
          {product.seller.isVerifiedSeller && ' · Verified seller'}
        </p>
        <p className={styles.text}>
          <span aria-hidden="true">★</span> {product.seller.rating.toFixed(1)} ·{' '}
          {product.seller.reviewsCount} reviews
        </p>
        {/* */}
        <Link to="/catalog" className={styles.link}>
          More from this seller
        </Link>
      </div>
    ),
  };

  return (
    <div>
      <Tabs
        items={items}
        value={tab}
        onChange={select}
        label="Product information"
        idPrefix="product"
      />
      <TabPanel idPrefix="product" id={tab}>
        <div className={styles.panel}>{content[tab]}</div>
      </TabPanel>
    </div>
  );
}
