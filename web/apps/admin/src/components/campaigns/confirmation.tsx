"use client";
import { useEffect, useRef } from "react";
import { getMessages } from "@malabak/i18n";
import { btnPrimary, btnOutline, card } from "@/components/ui";
const t = getMessages("ar").campaigns;
export function CampaignConfirmation({
    title,
    body,
    onConfirm,
    onClose,
}: {
    title: string;
    body: string;
    onConfirm: () => void;
    onClose: () => void;
}) {
    const dialog = useRef<HTMLDialogElement>(null);
    useEffect(() => {
        dialog.current?.showModal();
    }, []);
    return (
        <dialog
            ref={dialog}
            aria-labelledby="campaign-confirm-title"
            onCancel={(e) => {
                e.preventDefault();
                onClose();
            }}
            className={`${card} m-auto w-[min(92vw,480px)] rounded-2xl p-6 backdrop:bg-ink/40`}
        >
            <h2 id="campaign-confirm-title" className="text-lg font-bold">
                {title}
            </h2>
            <p className="my-4 whitespace-pre-wrap text-sm leading-relaxed">
                {body}
            </p>
            <div className="flex gap-3">
                <button
                    autoFocus
                    type="button"
                    className={btnOutline}
                    onClick={onClose}
                >
                    {t.cancel}
                </button>
                <button
                    type="button"
                    className={btnPrimary}
                    onClick={() => {
                        onConfirm();
                        onClose();
                    }}
                >
                    {t.confirm}
                </button>
            </div>
        </dialog>
    );
}
