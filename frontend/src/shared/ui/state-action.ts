import { useNavigate } from 'react-router-dom';

export type StateAction = {
  label: string;
  to?: string;
  onClick?: () => void;
};

export function useRunAction() {
  const navigate = useNavigate();
  return (action: StateAction) => {
    if (action.onClick) action.onClick();
    else if (action.to) navigate(action.to);
  };
}
