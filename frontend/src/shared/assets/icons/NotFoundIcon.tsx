import type { SVGProps } from 'react';

export function NotFoundIcon(props: SVGProps<SVGSVGElement>) {
    return (
        <svg
            width="88"
            height="80"
            viewBox="0 0 88 80"
            fill="none"
            xmlns="http://www.w3.org/2000/svg"
            aria-hidden="true"
            {...props}
        >
            <path
                d="M41 16H23C14.7157 16 8 22.7157 8 31V49C8 57.2843 14.7157 64 23 64H41C49.2843 64 56 57.2843 56 49V31C56 22.7157 49.2843 16 41 16Z"
                fill="#32141F"
                stroke="#70404F"
            />
            <path
                d="M65.9739 28.6905L40.5421 34.0962C37.841 34.6703 36.1168 37.3254 36.6909 40.0265L42.0966 65.4583C42.6708 68.1594 45.3258 69.8836 48.0269 69.3095L73.4588 63.9038C76.1598 63.3297 77.8841 60.6746 77.3099 57.9735L71.9042 32.5417C71.3301 29.8406 68.675 28.1163 65.9739 28.6905Z"
                fill="#D4AF37"
            />
            <path
                d="M66 22C69.866 22 73 18.866 73 15C73 11.134 69.866 8 66 8C62.134 8 59 11.134 59 15C59 18.866 62.134 22 66 22Z"
                fill="#70404F"
            />
            <path
                d="M10 73H78"
                stroke="#70404F"
                strokeWidth="2"
                strokeLinecap="round"
            />
        </svg>
    );
}