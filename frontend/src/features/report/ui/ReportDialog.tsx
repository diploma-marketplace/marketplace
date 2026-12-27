import { useState, type ReactNode } from 'react';
import { type ReportApiTarget } from '@/entities/report/api/reportsApi';
import { Button, Modal, Textarea } from '@/shared/ui';
import { REPORT_CONFIG } from '../model/reportConfig';
import styles from './ReportDialog.module.css'
import {useCreateReport} from "@/features/report/model/useCreateReport.ts";

interface Props {
    type: ReportApiTarget;
    targetId: number;
    preview: ReactNode;
    onClose: () => void;
}

export function ReportDialog({ type, targetId, preview, onClose }: Props) {
    const config = REPORT_CONFIG[type];
    const [reason, setReason] = useState('');
    const [description, setDescription] = useState('');
    const { mutate, isPending, error, isSuccess } = useCreateReport();

    return (
        <Modal open onClose={onClose} title={isSuccess ? 'Report submitted' : config.title} visibleTitle={!isSuccess} closable variant="reportForm">
            {isSuccess ? (
                <div className={styles.success}>
                    <span className={styles.check} aria-hidden="true">✓</span>
                    <h2>Report submitted</h2>
                    <p className={styles.note}>Thank you for helping keep Future Market safe. Our moderators will review your report.</p>
                    <div className={styles.actions}>
                        <Button variant="primary" onClick={onClose}>Done</Button>
                    </div>
                </div>
            ) : (
                <div>
                    {preview}

                    <fieldset className={styles.reasons}>
                        <legend>Reason for reporting *</legend>
                        {config.reasons.map((item) => (
                            <label key={item} className={styles.reason}>
                                <input type="radio" name="reason" checked={reason === item}
                                       onChange={() => setReason(item)} />
                                {item}
                            </label>
                        ))}
                    </fieldset>

                    <div className={styles.details}>
                        <Textarea label={config.detailsLabel} visibleLabel placeholder={config.placeholder}
                                  maxLength={config.maxLength} value={description}
                                  onChange={(e) => setDescription(e.target.value)}
                                  hint={`${description.length}/${config.maxLength}`} />
                    </div>

                    <p className={styles.note}>{config.note}</p>
                    {error && <p role="alert" className={styles.error}>{error.message}</p>}

                    <div className={styles.actions}>
                        <Button variant="secondary" onClick={onClose} className={styles.cancel}>Cancel</Button>
                        <Button variant="primary" disabled={!reason || isPending} className={styles.submit}
                                onClick={() =>
                                    mutate(
                                        { targetType: type, targetId, reason, description: description.trim() || undefined },
                                    )
                                }>
                            {isPending ? 'Submitting…' : 'Submit Report'}
                        </Button>
                    </div>
                </div>
            )}
        </Modal>
    );
}