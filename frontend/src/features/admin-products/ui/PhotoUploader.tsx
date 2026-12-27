import { useEffect, useRef, useState, type DragEvent } from 'react';
import { LIMITS, PHOTO_TYPES, type Photo } from '../model/formValues.ts';
import styles from './PhotoUploader.module.css';

interface PhotoUploaderProps {
    photos: Photo[];
    onChange: (photos: Photo[]) => void;
    error?: string;
    disabled?: boolean;
}

const previews = new WeakMap<File, string>();

function previewUrl(photo: Photo): string {
    if (typeof photo === 'string') return photo;
    const file = photo;
    let url = previews.get(file);
    if (!url) {
        url = URL.createObjectURL(file);
        previews.set(file, url);
    }
    return url;
}

function releasePreview(photo: Photo) {
    if (typeof photo === 'string') return;
    const file = photo;
    const url = previews.get(file);
    if (url) URL.revokeObjectURL(url);
    previews.delete(file);
}

const photoName = (photo: Photo) => (typeof photo === 'string' ? decodeURIComponent(photo.split('/').pop() ?? photo) : photo.name);

const photoKey = (photo: Photo) =>
    typeof photo === 'string' ? photo : `${photo.name}-${photo.size}-${photo.lastModified}`;

function Thumb({ photo, index, onRemove, onMakeMain }: {
    photo: Photo;
    index: number;
    onRemove: () => void;
    onMakeMain: () => void;
}) {
    return (
        <li className={styles.thumb}>
            <img src={previewUrl(photo)} alt={`Photo ${index + 1}: ${photoName(photo)}`} className={styles.image} />
            {index === 0 ? (
                <span className={styles.main}>Main</span>
            ) : (
                <button type="button" className={styles.makeMain} onClick={onMakeMain}>
                    Make main
                </button>
            )}
            <button type="button" className={styles.remove} aria-label={`Remove photo ${index + 1}`} onClick={onRemove}>
                ×
            </button>
        </li>
    );
}

export function PhotoUploader({ photos, onChange, error, disabled = false }: PhotoUploaderProps) {
    const inputRef = useRef<HTMLInputElement>(null);
    const [dragging, setDragging] = useState(false);
    const [notice, setNotice] = useState<string | null>(null);
    const photosRef = useRef(photos);

    useEffect(() => {
        photosRef.current = photos;
    }, [photos]);

    useEffect(() => () => photosRef.current.forEach(releasePreview), []);

    const addFiles = (incoming: File[]) => {
        const skipped: string[] = [];
        const accepted: File[] = [];

        for (const file of incoming) {
            if (!PHOTO_TYPES.includes(file.type)) skipped.push(`${file.name} (use JPG, PNG or WebP)`);
            else if (file.size > LIMITS.photoBytes) skipped.push(`${file.name} (over 5 MB)`);
            else if (photos.length + accepted.length >= LIMITS.photosMax) skipped.push(`${file.name} (limit is ${LIMITS.photosMax} photos)`);
            else accepted.push(file);
        }

        setNotice(skipped.length > 0 ? `Skipped: ${skipped.join(', ')}.` : null);
        if (accepted.length > 0) onChange([...photos, ...accepted]);
    };

    const handleDrop = (event: DragEvent) => {
        event.preventDefault();
        setDragging(false);
        if (!disabled) addFiles(Array.from(event.dataTransfer.files));
    };

    const makeMain = (index: number) => onChange([photos[index], ...photos.filter((_, i) => i !== index)]);

    return (
        <div className={styles.root}>
            <div className={styles.header}>
                <span id="photos-label" className={styles.label}>Photos *</span>
                <span className={styles.count} aria-live="polite">{photos.length} / {LIMITS.photosMax} photos</span>
            </div>

            <div
                className={[styles.zone, dragging ? styles.dragging : '', error ? styles.invalid : ''].filter(Boolean).join(' ')}
                onDragOver={(event) => { event.preventDefault(); if (!disabled) setDragging(true); }}
                onDragLeave={() => setDragging(false)}
                onDrop={handleDrop}
            >
                <input
                    ref={inputRef}
                    type="file"
                    multiple
                    accept={PHOTO_TYPES.join(',')}
                    className="visually-hidden"
                    tabIndex={-1}
                    aria-hidden="true"
                    disabled={disabled}
                    onChange={(event) => {
                        addFiles(Array.from(event.target.files ?? []));
                        event.target.value = '';
                    }}
                />
                <button
                    type="button"
                    className={styles.upload}
                    aria-labelledby="photos-label"
                    aria-describedby="photos-hint"
                    disabled={disabled || photos.length >= LIMITS.photosMax}
                    onClick={() => inputRef.current?.click()}
                >
                    + Upload photos
                </button>
                <p id="photos-hint" className={styles.hint}>
                    Drag and drop images here · Maximum {LIMITS.photosMax} photos
                </p>
            </div>

            {notice && <p className={styles.notice} role="status">{notice}</p>}
            {error && <p className={styles.error} role="alert">{error}</p>}

            {photos.length > 0 && (
                <ul className={styles.grid}>
                    {photos.map((photo, index) => (
                        <Thumb
                            key={photoKey(photo)}
                            photo={photo}
                            index={index}
                            onRemove={() => {
                                releasePreview(photo);
                                onChange(photos.filter((_, i) => i !== index));
                            }}
                            onMakeMain={() => makeMain(index)}
                        />
                    ))}
                </ul>
            )}
        </div>
    );
}