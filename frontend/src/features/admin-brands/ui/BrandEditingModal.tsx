import {Modal} from "@/shared/ui";
import { type BrandInput, useBrands} from "@/entities/brand";
import {toFormValues} from "../model/formValues.ts";
import {mapBrandError} from "../model/mapBrandError.ts";
import {useUpdateBrand} from "../model/useUpdateBrand.ts";
import {BrandForm} from "./BrandForm.tsx";
import styles from "./BrandModal.module.css";
import {useMemo} from "react";

interface EditBrandModalProps {
    brandId: number | null;
    onClose: () => void;
}

export function EditBrandModal({brandId, onClose}: EditBrandModalProps) {
    const brands = useBrands()
    const update = useUpdateBrand();

    const brand = useMemo(
        () => (brandId === null ? undefined : brands.data?.find((b) => b.id === brandId)),
        [brands.data, brandId],
    );

    const submit = async (input: BrandInput) => {
        if (!brandId) return null;
        try {
            await update.mutateAsync({id: brandId, input});
            onClose();
            return null;
        } catch (error) {
            return mapBrandError(error);
        }
    };

    return (
        <Modal open={brandId !== null} onClose={onClose} title="Edit brand" size="md" visibleTitle closable>
            {brand && (
                <>
                    <p className={styles.description}>Update this brand's details.</p>
                    <BrandForm
                        key={brand.id}
                        initialValues={toFormValues(brand)}
                        submitLabel="Save changes"
                        pendingLabel="Saving…"
                        onSubmit={submit}
                        onCancel={onClose}
                    />
                </>
            )}
        </Modal>
    );
}