import type { SVGProps } from 'react';

export function ForbiddenIcon(props: SVGProps<SVGSVGElement>) {
    return (
        <svg
            width="80"
            height="80"
            viewBox="0 0 80 80"
            fill="none"
            xmlns="http://www.w3.org/2000/svg"
            aria-hidden="true"
            {...props}
        >
            <path
                d="M55 1H25C11.7452 1 1 11.7452 1 25V55C1 68.2548 11.7452 79 25 79H55C68.2548 79 79 68.2548 79 55V25C79 11.7452 68.2548 1 55 1Z"
                fill="#2A2227"
            />
            <path
                d="M29 34V26C29 23.0826 30.1589 20.2847 32.2218 18.2218C34.2847 16.1589 37.0826 15 40 15C42.9174 15 45.7153 16.1589 47.7782 18.2218C49.8411 20.2847 51 23.0826 51 26V34"
                stroke="#D4AF37"
                strokeWidth="3"
                strokeLinecap="round"
            />
            <path
                d="M28 34H52C55.3137 34 58 36.6863 58 40V57C58 60.3137 55.3137 63 52 63H28C24.6863 63 22 60.3137 22 57V40C22 36.6863 24.6863 34 28 34Z"
                stroke="#D4AF37"
                strokeWidth="3"
            />
            <path
                d="M40 49C41.6569 49 43 47.6569 43 46C43 44.3431 41.6569 43 40 43C38.3431 43 37 44.3431 37 46C37 47.6569 38.3431 49 40 49Z"
                fill="#D4AF37"
            />
            <path
                d="M40 49V54"
                stroke="#D4AF37"
                strokeWidth="3"
                strokeLinecap="round"
            />
        </svg>
    );
}