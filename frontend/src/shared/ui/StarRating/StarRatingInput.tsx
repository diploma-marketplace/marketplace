import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Star } from './Star';
import styles from './StarRating.module.css';

interface StarRatingInputProps {
  label: string;
  /** 0 means "not chosen yet" */
  value: number;
  onChange: (value: number) => void;
  error?: string;
  disabled?: boolean;
}

const OPTIONS = [1, 2, 3, 4, 5];

// native radio buttons: arrow keys, focus and screen readers work out of the box
export function StarRatingInput({ label, value, onChange, error, disabled }: StarRatingInputProps) {
  const { t } = useTranslation();
  const [hovered, setHovered] = useState(0);
  const name = useId();
  const errorId = `${name}-error`;
  const shown = hovered || value;

  return (
    <fieldset
      className={styles.fieldset}
      disabled={disabled}
      aria-describedby={error ? errorId : undefined}
    >
      <legend className={styles.legend}>{label}</legend>
      <div className={styles.options} onMouseLeave={() => setHovered(0)}>
        {OPTIONS.map((option) => (
          <label key={option} className={styles.option} onMouseEnter={() => setHovered(option)}>
            <input
              type="radio"
              className="visually-hidden"
              name={name}
              value={option}
              checked={value === option}
              onChange={() => onChange(option)}
              aria-invalid={error ? true : undefined}
            />
            <Star className={option <= shown ? styles.filled : styles.empty} />
            <span className="visually-hidden">{t('reviews.ratingOutOf', { value: option })}</span>
          </label>
        ))}
      </div>
      {error && (
        <p id={errorId} className={styles.error}>
          {error}
        </p>
      )}
    </fieldset>
  );
}
