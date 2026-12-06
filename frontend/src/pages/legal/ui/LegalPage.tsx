import { useEffect } from 'react';
import { DRAFT_NOTICE, type LegalDocument } from '../content';
import styles from './LegalPage.module.css';

export function LegalPage({ document: doc }: { document: LegalDocument }) {
  useEffect(() => {
    window.scrollTo({ top: 0 });
  }, [doc]);

  return (
    <article className={styles.page}>
      <h1 className={styles.title}>{doc.title}</h1>
      <p className={styles.meta}>Last updated: {doc.updated}</p>
      <p className={styles.draft} role="note">
        {DRAFT_NOTICE}
      </p>

      {doc.sections.map((section) => (
        <section key={section.heading} className={styles.section}>
          <h2 className={styles.heading}>{section.heading}</h2>
          {section.paragraphs?.map((text) => (
            <p key={text}>{text}</p>
          ))}
          {section.items && (
            <ul>
              {section.items.map((item) => (
                <li key={item}>{item}</li>
              ))}
            </ul>
          )}
        </section>
      ))}
    </article>
  );
}
