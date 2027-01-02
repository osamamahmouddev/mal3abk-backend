"use client";

import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { getMessages } from "@malabak/i18n";
import { api, unwrap } from "@/lib/api";
import { Pager, QueryState, fmtDateTime, num, useNotice } from "@/components/admin";
import { card, muted, btnOutline, btnDanger, ReasonModal, type ReasonRequest } from "@/components/ui";

const text = getMessages("ar").internalGames;
type Game = Schemas["InternalGameDto"];
const label = (labels: Record<string, string>, value: number | undefined | null) => labels[String(value ?? 0)] ?? "—";

export function InternalGames({ teamId }: { teamId: string }) {
  const [page, setPage] = useState(1);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [reason, setReason] = useState<ReasonRequest | null>(null);
  const cache = useQueryClient();
  const notice = useNotice();
  const games = useQuery({
    queryKey: ["admin-internal-games", teamId, page],
    queryFn: () => unwrap(api.GET("/api/v1/admin/moderation/teams/{teamId}/internal-games", {
      params: { path: { teamId }, query: { page, pageSize: 20 } },
    })),
  });
  const details = useQuery({
    queryKey: ["admin-internal-game", selectedId], enabled: !!selectedId,
    queryFn: () => unwrap(api.GET("/api/v1/admin/moderation/internal-games/{id}", {
      params: { path: { id: selectedId! } },
    })),
  });
  const cancel = useMutation({
    mutationFn: ({ game, reason }: { game: Game; reason: string }) => unwrap(api.POST("/api/v1/admin/moderation/internal-games/{id}/cancel", {
      params: { path: { id: game.id! } }, body: { version: game.version, reason },
    })),
    onSuccess: async () => {
      notice.ok(text.cancelled);
      await Promise.all([cache.invalidateQueries({ queryKey: ["admin-internal-games", teamId] }), cache.invalidateQueries({ queryKey: ["admin-internal-game"] })]);
    },
    onError: async (error: Error) => {
      notice.fail(error);
      await Promise.all([cache.invalidateQueries({ queryKey: ["admin-internal-games", teamId] }), cache.invalidateQueries({ queryKey: ["admin-internal-game"] })]);
    },
  });
  return <div className="space-y-4">
    {notice.node}
    <p className={muted}>{text.noBooking}</p>
    <QueryState query={games} isEmpty={(data) => !data.items?.length} empty={text.empty}>
      {(data) => <>
        <div className="space-y-3">{data.items?.map((game) => <div key={game.id} className={`${card} rounded-[18px] flex flex-wrap items-center justify-between gap-3 p-4`}>
          <div><h3 className="font-semibold text-slate-900">{game.title}</h3><p className={muted}>{fmtDateTime(game.startsAtUtc)} · {label(text.status, game.status)} · {num(game.playersPerSide)} × {num(game.playersPerSide)}</p></div>
          <button type="button" className={btnOutline} onClick={() => setSelectedId(game.id!)}>{text.details}</button>
        </div>)}</div>
        <Pager page={page} pageSize={20} total={data.totalCount ?? 0} onChange={setPage} />
      </>}
    </QueryState>
    {selectedId && <QueryState query={details}>{(game) => <section className={`${card} rounded-[18px] space-y-4 p-5`}>
      <div className="flex flex-wrap items-center justify-between gap-3"><h3 className="font-bold">{game.title}</h3>
        {game.canCancel && <button type="button" className={btnDanger} disabled={cancel.isPending} onClick={() => setReason({ title: text.cancel, body: text.cancelBody, confirmLabel: text.cancel, onConfirm: (reason) => cancel.mutate({ game, reason }) })}>{text.cancel}</button>}
      </div>
      <p className={muted}>{fmtDateTime(game.startsAtUtc)} · {label(text.status, game.status)}</p>
      <p className={muted}>{text.deadline}: {fmtDateTime(game.responseDeadlineUtc)}</p>
      {game.location && <p>{game.location}</p>}
      {game.cancellationReason && <p>{text.reason}: {game.cancellationReason}</p>}
      <h4 className="font-semibold">{text.members}</h4>
      <ul className="divide-y divide-slate-100">{game.participants?.map((player) => <li key={player.playerId} className="flex flex-wrap justify-between gap-2 py-3 text-sm">
        <span className="font-medium">{player.playerName}</span><span className={muted}>{label(text.attendance, player.attendance)} · {label(text.side, player.side)}</span>
      </li>)}</ul>
    </section>}</QueryState>}
    <ReasonModal request={reason} onClose={() => setReason(null)} />
  </div>;
}
