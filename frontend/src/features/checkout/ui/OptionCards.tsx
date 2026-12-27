import styles from './Checkout.module.css';

interface OptionCardsProps<T extends string> {
  name: string;
  legend: string;
  value: T;
  options: { value: T; title: string; hint: string }[];
  onChange: (value: T) => void;
  column?: boolean;
}

export function OptionCards<T extends string>({
  name,
  legend,
  value,
  options,
  onChange,
  column = false,
}: OptionCardsProps<T>) {
  return (
    <fieldset className={[styles.options, column ? styles.column : ''].filter(Boolean).join(' ')}>
      <legend className="visually-hidden">{legend}</legend>
      {options.map((option) => (
        <label key={option.value} className={styles.option}>
          <input
            type="radio"
            name={name}
            value={option.value}
            checked={value === option.value}
            onChange={() => onChange(option.value)}
          />
          <span>
            <strong>{option.title}</strong>
            <span className={styles.hint}>{option.hint}</span>
          </span>
        </label>
      ))}
    </fieldset>
  );
}
