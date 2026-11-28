import { useRef, useState, type MouseEvent, type PointerEvent } from 'react';
import styles from './ProductGallery.module.css';

interface ProductGalleryProps {
  images: string[];
  title: string;
}

interface Origin {
  x: number;
  y: number;
}

export function ProductGallery({ images, title }: ProductGalleryProps) {
  const [index, setIndex] = useState(0);
  const [zoomed, setZoomed] = useState(false);
  const [origin, setOrigin] = useState<Origin>({ x: 50, y: 50 });
  const lastPointer = useRef<string>('keyboard');

  if (images.length === 0) {
    return (
      <div className={styles.root}>
        <div className={`${styles.frame} ${styles.empty}`} role="img" aria-label="No photo">
          No photo
        </div>
      </div>
    );
  }

  const current = Math.min(index, images.length - 1);

  const updateOrigin = (event: MouseEvent<HTMLElement>) => {
    const rect = event.currentTarget.getBoundingClientRect();
    setOrigin({
      x: ((event.clientX - rect.left) / rect.width) * 100,
      y: ((event.clientY - rect.top) / rect.height) * 100,
    });
  };

  const handlePointerMove = (event: PointerEvent<HTMLButtonElement>) => {
    lastPointer.current = event.pointerType;
    if (event.pointerType !== 'mouse') return;
    updateOrigin(event);
    setZoomed(true);
  };

  const handleClick = (event: MouseEvent<HTMLButtonElement>) => {
    if (lastPointer.current === 'mouse') return;
    if (!zoomed && event.detail > 0) updateOrigin(event);
    setZoomed((value) => !value);
  };

  const select = (i: number) => {
    setIndex(i);
    setZoomed(false);
  };

  return (
    <div className={styles.root}>
      {images.length > 1 && (
        <ul className={styles.thumbs} aria-label="Product photos">
          {images.map((src, i) => (
            <li key={`${src}-${i}`}>
              <button
                type="button"
                className={i === current ? `${styles.thumb} ${styles.thumbActive}` : styles.thumb}
                aria-label={`Photo ${i + 1} of ${images.length}`}
                aria-current={i === current ? 'true' : undefined}
                onClick={() => select(i)}
              >
                <img src={src} alt="" loading="lazy" />
              </button>
            </li>
          ))}
        </ul>
      )}

      <button
        type="button"
        className={zoomed ? `${styles.frame} ${styles.frameZoomed}` : styles.frame}
        aria-label="Zoom photo"
        aria-pressed={zoomed}
        onPointerMove={handlePointerMove}
        onPointerLeave={(event) => {
          if (event.pointerType === 'mouse') setZoomed(false);
        }}
        onClick={handleClick}
      >
        <img
          className={styles.image}
          src={images[current]}
          alt={`${title}, photo ${current + 1}`}
          style={{
            transformOrigin: `${origin.x}% ${origin.y}%`,
            transform: zoomed ? 'scale(2.2)' : 'none',
          }}
          draggable={false}
        />
      </button>
    </div>
  );
}