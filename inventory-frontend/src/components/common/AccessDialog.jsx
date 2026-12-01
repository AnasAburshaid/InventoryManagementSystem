import { useEffect, useRef } from 'react';
import { ShieldAlert } from 'lucide-react';

export default function AccessDialog({ title, message, detail, onClose }) {
    const dialog = useRef(null);

    useEffect(() => {
        const element = dialog.current;
        if (element && !element.open) element.showModal();
        return () => {
            if (element?.open) element.close();
        };
    }, []);

    return (
        <dialog ref={dialog} aria-label={title}
            onCancel={(event) => { event.preventDefault(); onClose(); }}
            className="m-auto w-[min(90vw,26rem)] rounded-2xl border border-slate-200 bg-white p-6 text-slate-900 shadow-2xl backdrop:bg-slate-950/60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
            <div className="mb-4 grid size-10 place-items-center rounded-xl bg-amber-100 text-amber-800 dark:bg-amber-950 dark:text-amber-300">
                <ShieldAlert size={21} aria-hidden="true" />
            </div>
            <h2 className="text-lg font-semibold">{title}</h2>
            <p className="mt-2 text-sm leading-relaxed text-slate-700 dark:text-slate-300">{message}</p>
            {detail && <p className="mt-2 text-sm text-slate-600 dark:text-slate-400">{detail}</p>}
            <button type="button" autoFocus onClick={onClose}
                className="mt-5 rounded-lg bg-blue-700 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-800">
                Close
            </button>
        </dialog>
    );
}
