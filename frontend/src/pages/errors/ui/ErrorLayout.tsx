import styles from './Error.module.css';
import type {ReactNode} from 'react';
import {Button} from "@/shared/ui";
import {useNavigate} from "react-router-dom";

export type ErrorAction = {
    label: string;
    to?: string;
    onClick?: () => void;
}

type Props = {
    icon?: ReactNode;
    code: string;
    title: string;
    text?: string;
    mainAction: ErrorAction;
    secondaryAction?: ErrorAction;
};

export function ErrorLayout({ icon, code, title, text, mainAction, secondaryAction }: Props) {
    const navigate = useNavigate();

    const run = (action: ErrorAction) => {
        if (action.onClick) action.onClick();
        else if(action.to) navigate(action.to);
    };

    return (
        <section className={styles.root}>
            {icon}
            <h1 className={styles.code}>{code}</h1>
            <h2 className={styles.title}>{title}</h2>
            {text && <p className={styles.text}>{text}</p>}
            <div className={styles.actions}>
                <Button variant="primary" onClick={() => run(mainAction)}>{mainAction.label}</Button>
                {secondaryAction && (
                    <Button variant="ghost" onClick={() => run(secondaryAction)}>{secondaryAction.label}</Button>
                )}
            </div>
        </section>
    );
}