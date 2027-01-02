"use client";
import { useState } from "react";
import type { Schemas } from "@malabak/api-client";
import { getMessages } from "@malabak/i18n";
import { Field, TextInput, Select } from "@/components/admin";
import { btnPrimary, card } from "@/components/ui";
const t = getMessages("ar").campaigns;
type Input = Schemas["CampaignMessageInput"];
export function MessageForm({
    message,
    version,
    busy,
    onSave,
}: {
    message?: Schemas["CampaignMessageDto"];
    version: number;
    busy: boolean;
    onSave: (input: Input) => void;
}) {
    const [titleAr, setTitleAr] = useState(message?.titleAr ?? "");
    const [bodyAr, setBodyAr] = useState(message?.bodyAr ?? "");
    const [titleEn, setTitleEn] = useState(message?.titleEn ?? "");
    const [bodyEn, setBodyEn] = useState(message?.bodyEn ?? "");
    const [destination, setDestination] = useState<Input["destination"]>(
        message?.destination ?? 0,
    );
    return (
        <form
            className={`${card} rounded-[18px] space-y-4 p-5`}
            onSubmit={(e) => {
                e.preventDefault();
                onSave({
                    titleAr,
                    bodyAr,
                    titleEn,
                    bodyEn,
                    destination,
                    version,
                });
            }}
        >
            <h3 className="font-bold">{message ? t.edit : t.add}</h3>
            <Field label={t.titleAr}>
                <TextInput
                    aria-label={t.titleAr}
                    required
                    maxLength={120}
                    value={titleAr}
                    onChange={(e) => setTitleAr(e.target.value)}
                />
            </Field>
            <Field label={t.bodyAr}>
                <textarea
                    aria-label={t.bodyAr}
                    required
                    maxLength={1000}
                    rows={3}
                    className="w-full rounded-xl border border-slate-200 bg-white p-3 text-sm focus-visible:outline-brand-red"
                    value={bodyAr}
                    onChange={(e) => setBodyAr(e.target.value)}
                />
            </Field>
            <Field label={t.titleEn}>
                <TextInput
                    dir="ltr"
                    aria-label={t.titleEn}
                    maxLength={120}
                    value={titleEn}
                    onChange={(e) => setTitleEn(e.target.value)}
                />
            </Field>
            <Field label={t.bodyEn}>
                <textarea
                    dir="ltr"
                    aria-label={t.bodyEn}
                    maxLength={1000}
                    rows={3}
                    className="w-full rounded-xl border border-slate-200 bg-white p-3 text-sm focus-visible:outline-brand-red"
                    value={bodyEn}
                    onChange={(e) => setBodyEn(e.target.value)}
                />
            </Field>
            <Field label={t.destination}>
                <Select
                    label={t.destination}
                    value={String(destination)}
                    onChange={(v) =>
                        setDestination(Number(v) as Input["destination"])
                    }
                    options={Object.entries(t.destinations)}
                />
            </Field>
            <button type="submit" className={btnPrimary} disabled={busy}>
                {t.save}
            </button>
        </form>
    );
}
