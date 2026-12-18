import { useTranslation } from 'react-i18next';
import { Modal } from '@/shared/ui';
import { useCartModal } from '@/features/cart-modal';
import { CartPage } from '@/pages/cart';

export function CartModal() {
  const { isOpen, close } = useCartModal();
  const { t } = useTranslation();

  return (
    <Modal
      open={isOpen}
      onClose={close}
      title={t('cart.title')}
      size="wide"
    >
      {isOpen && <CartPage />}
    </Modal>
  );
}