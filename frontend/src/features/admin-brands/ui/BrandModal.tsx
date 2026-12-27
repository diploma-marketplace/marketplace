import {Modal} from "@/shared/ui";
import type {BrandInput} from "@/entities/brand";
import {mapBrandError} from "../model/mapBrandError.ts";
import {useCreateBrand} from "../model/useCreateBrand.ts";
import {BrandForm} from "./BrandForm.tsx";
import styles from "./BrandModal.module.css";

interface AddBrandModalProps {
    open: boolean;
    onClose: () => void;
}

export function BrandModal({open, onClose}: AddBrandModalProps) {
    const create = useCreateBrand();

    const submit = async (input: BrandInput) => {
        try {
            await create.mutateAsync({input});
            onClose();
            return null;
        } catch (error) {
            return mapBrandError(error);
        }
    };

    return (
        <Modal open={open} onClose={onClose} title="Add brand" size="lg" variant="form" visibleTitle closable>
            {open && (
                <>
                    <p className={styles.description}>Add a brand for sellers to use in product listings.</p>
                    <BrandForm
                        submitLabel="Add brand"
                        pendingLabel="Adding…"
                        onSubmit={submit}
                        onCancel={onClose}
                    />
                </>
            )}
        </Modal>
    );
}