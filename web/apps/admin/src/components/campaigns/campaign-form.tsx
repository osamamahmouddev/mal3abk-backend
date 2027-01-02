"use client";
import { useState } from "react";
import type { Schemas } from "@malabak/api-client";
import { getMessages } from "@malabak/i18n";
import { Field, TextInput, Select } from "@/components/admin";
import { btnPrimary, card, muted } from "@/components/ui";
const t = getMessages("ar").campaigns;
type Input = Schemas["CampaignInput"];
type Campaign = Schemas["CampaignDto"];

export function CampaignForm({
    campaign,
    busy,
    onSave,
}: {
    campaign?: Campaign;
    busy: boolean;
    onSave: (input: Input) => void;
}) {
    const [name, setName] = useState(campaign?.name ?? "");
    const [frequency, setFrequency] = useState<Input["frequency"]>(
        campaign?.frequency ?? 2,
    );
    const [time, setTime] = useState(
        `${String(Math.floor((campaign?.minuteOfDay ?? 1140) / 60)).padStart(2, "0")}:${String((campaign?.minuteOfDay ?? 1140) % 60).padStart(2, "0")}`,
    );
    const [day, setDay] = useState(campaign?.weekDay ?? 3);
    const [enabled, setEnabled] = useState(campaign?.enabled ?? false);
    const [once, setOnce] = useState(() => {
        if (!campaign?.onceAtUtc) return "";
        const d = new Date(campaign.onceAtUtc);
        d.setMinutes(d.getMinutes() - d.getTimezoneOffset());
        return d.toISOString().slice(0, 16);
    });
    return (
        <form
            className={`${card} rounded-[18px] space-y-4 p-5`}
            onSubmit={(e) => {
                e.preventDefault();
                const [h, m] = time.split(":").map(Number);
                onSave({
                    name,
                    frequency,
                    minuteOfDay: h * 60 + m,
                    weekDay: day,
                    enabled,
                    onceAtUtc:
                        frequency === 1 && once
                            ? new Date(once).toISOString()
                            : null,
                    version: campaign?.version ?? 0,
                });
            }}
        >
            <Field label={t.name}>
                <TextInput
                    aria-label={t.name}
                    value={name}
                    onChange={(e) => setName(e.target.value)}
                    required
                    maxLength={100}
                />
            </Field>
            <div className="grid gap-4 sm:grid-cols-2">
                <Field label={t.frequency}>
                    <Select
                        label={t.frequency}
                        value={String(frequency)}
                        onChange={(v) =>
                            setFrequency(Number(v) as Input["frequency"])
                        }
                        options={Object.entries(t.frequencies)}
                    />
                </Field>
                {(frequency === 2 || frequency === 3) && (
                    <Field label={t.time}>
                        <TextInput
                            aria-label={t.time}
                            type="time"
                            required
                            value={time}
                            onChange={(e) => setTime(e.target.value)}
                        />
                    </Field>
                )}
                {frequency === 3 && (
                    <Field label={t.day}>
                        <Select
                            label={t.day}
                            value={String(day)}
                            onChange={(v) => setDay(Number(v))}
                            options={Object.entries(t.days)}
                        />
                    </Field>
                )}
                {frequency === 1 && (
                    <Field label={t.once}>
                        <TextInput
                            aria-label={t.once}
                            type="datetime-local"
                            required
                            value={once}
                            onChange={(e) => setOnce(e.target.value)}
                        />
                    </Field>
                )}
            </div>
            {frequency !== 0 && (
                <label className="flex items-center gap-2 text-sm">
                    <input
                        type="checkbox"
                        checked={enabled}
                        onChange={(e) => setEnabled(e.target.checked)}
                    />
                    {t.enabled}
                </label>
            )}
            {!campaign?.messages?.length && (
                <p className={muted}>{t.enableHint}</p>
            )}
            <button type="submit" className={btnPrimary} disabled={busy}>
                {t.save}
            </button>
        </form>
    );
}
