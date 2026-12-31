"use client";

import { getMessages } from "@malabak/i18n";
import React, { useEffect, useState } from "react";
import Image from "next/image";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useQuery } from "@tanstack/react-query";
import type { SessionUser } from "@malabak/bff/server";
import { adminLogout } from "@/app/auth-actions";
import { api, unwrap } from "@/lib/api";
import { SessionGate } from "./SessionGate";
import { TopProgressBar } from "./TopProgressBar";
import { Pitch } from "./icons";
import {
    BadgeCheck,
    BellRing,
    CalendarDays,
    ChartColumn,
    ChevronDown,
    ChartNoAxesCombined,
    ClipboardList,
    HandCoins,
    Handshake,
    Hourglass,
    LayoutDashboard,
    LifeBuoy,
    LogOut,
    type LucideIcon,
    MapPin,
    Megaphone,
    Menu,
    MessageCircle,
    MessageSquareHeart,
    ReceiptText,
    Scale,
    ScrollText,
    Settings,
    ShieldCheck,
    Sparkles,
    Star,
    Trash2,
    Trophy,
    UserCog,
    Users,
    X,
} from "lucide-react";
import { BASE_PATH, withBase } from "@/lib/base-path";

const adminApi = api as any;

type NavItem = {
    key: string;
    title: string;
    href: string;
    icon: LucideIcon | typeof Pitch;
};

/**
 * Admin app sections in groups. Each link carries the navigation key the API returns for the signed-in staff
 * member's permissions; a link shows only with its key and a group only with at least one link.
 */
const GROUPS: { id: string; title: string | null; items: NavItem[] }[] = [
    {
        id: "home",
        title: null,
        items: [
            {
                key: "dashboard",
                title: "نظرة عامة",
                href: "/overview",
                icon: LayoutDashboard,
            },
        ],
    },
    {
        id: "venues",
        title: "الملاعب",
        items: [
            { key: "venues", title: "الملاعب", href: "/venues", icon: Pitch },
            {
                key: "approvals",
                title: "موافقات الملاعب",
                href: "/approvals",
                icon: BadgeCheck,
            },
            {
                key: "crm",
                title: "متابعة الملاعب",
                href: "/crm",
                icon: Handshake,
            },
            {
                key: "venue-recommendations",
                title: "ترشيحات الملاعب",
                href: "/venue-recommendations",
                icon: MapPin,
            },
            {
                key: "approvals",
                title: "تقييمات الملاعب",
                href: "/reviews",
                icon: Star,
            },
            {
                key: "featured",
                title: "ملاعب مميزة",
                href: "/featured",
                icon: Sparkles,
            },
            { key: "settings", title: "المناطق", href: "/areas", icon: MapPin },
        ],
    },
    {
        id: "money",
        title: "الحجوزات والفلوس",
        items: [
            {
                key: "bookings",
                title: "الحجوزات",
                href: "/bookings",
                icon: ClipboardList,
            },
            {
                key: "deposits",
                title: "مراجعة العرابين",
                href: "/deposits",
                icon: ReceiptText,
            },
            {
                key: "disputes",
                title: "نزاعات الإيصالات",
                href: "/disputes",
                icon: Scale,
            },
            {
                key: "payouts",
                title: "مستحقات الملاعب",
                href: "/payouts",
                icon: HandCoins,
            },
            {
                key: "invoices",
                title: "الإيرادات والتقارير",
                href: "/reports",
                icon: ChartColumn,
            },
        ],
    },
    {
        id: "players",
        title: "اللاعبين والمجتمع",
        items: [
            { key: "users", title: "المستخدمين", href: "/users", icon: Users },
            {
                key: "moderation",
                title: "الفرق والمجتمع",
                href: "/teams",
                icon: Trophy,
            },
            {
                key: "moderation",
                title: "مراقبة الشات",
                href: "/chat",
                icon: MessageCircle,
            },
            {
                key: "support",
                title: "تذاكر الدعم",
                href: "/support",
                icon: LifeBuoy,
            },
            {
                key: "users",
                title: "آراء المستخدمين",
                href: "/feedback",
                icon: MessageSquareHeart,
            },
        ],
    },
    {
        id: "growth",
        title: "التسويق والنمو",
        items: [
            { key: "notification-campaigns", title: getMessages("ar").campaigns.title, href: "/notification-campaigns", icon: BellRing },
            {
                key: "users",
                title: "قائمة الانتظار",
                href: "/waitlist",
                icon: Hourglass,
            },
            {
                key: "meta",
                title: "إعلانات Meta",
                href: "/meta",
                icon: Megaphone,
            },
            {
                key: "analytics",
                title: "تحليلات صفحة الهبوط",
                href: "/landing-analytics",
                icon: ChartNoAxesCombined,
            },
        ],
    },
    {
        id: "system",
        title: "النظام",
        items: [
            {
                key: "settings",
                title: "إعدادات المنصة",
                href: "/settings",
                icon: Settings,
            },
            {
                key: "accounts",
                title: "حسابات الفريق",
                href: "/accounts",
                icon: UserCog,
            },
            {
                key: "audit",
                title: "سجل التدقيق",
                href: "/audit",
                icon: ScrollText,
            },
            {
                key: "trash",
                title: "المحذوف مؤخراً",
                href: "/trash",
                icon: Trash2,
            },
        ],
    },
];

const COLLAPSED_KEY = "admin-nav-collapsed";

function readCollapsed(): string[] {
    try {
        const raw = window.localStorage.getItem(COLLAPSED_KEY);
        const parsed: unknown = raw ? JSON.parse(raw) : [];
        return Array.isArray(parsed)
            ? parsed.filter((x): x is string => typeof x === "string")
            : [];
    } catch {
        return [];
    }
}

function saveCollapsed(ids: string[]) {
    try {
        window.localStorage.setItem(COLLAPSED_KEY, JSON.stringify(ids));
    } catch {
        // Remembering which groups are folded is a convenience only.
    }
}

function Brand({ height = "h-8" }: { height?: string; size?: string }) {
    return (
        <div className="flex items-center gap-2">
            <Image
                src={withBase("/images/logo-horizontal-darkbg.png")}
                alt="ملعبك"
                width={140}
                height={44}
                className={`${height} w-auto object-contain`}
                priority
            />
            <span className="text-[11px] font-bold text-white bg-brand-red rounded-md px-2 py-0.5 whitespace-nowrap">
                الإدارة
            </span>
        </div>
    );
}

const toArabicDigits = (n: number) =>
    String(n).replace(/[0-9]/g, (d) => "٠١٢٣٤٥٦٧٨٩"[Number(d)]);

function SideNav({
    pathname,
    user,
    onClose,
}: {
    pathname: string;
    user: SessionUser;
    onClose?: () => void;
}) {
    const router = useRouter();
    const [pendingHref, setPendingHref] = useState<string | null>(null);

    useEffect(() => {
        setPendingHref(null);
    }, [pathname]);

    const navigation = useQuery({
        queryKey: ["admin-navigation"],
        queryFn: () => unwrap(api.GET("/api/v1/admin/navigation")),
        staleTime: 5 * 60_000,
    });
    const keys = new Set((navigation.data ?? []).map((n) => n.key));
    const groups = GROUPS.map((g) => ({
        ...g,
        items: g.items.filter((item) => keys.has(item.key)),
    })).filter((g) => g.items.length > 0);
    const items = groups.flatMap((g) => g.items);
    const [collapsed, setCollapsed] = useState<string[]>([]);
    useEffect(() => setCollapsed(readCollapsed()), []);
    const toggle = (id: string) =>
        setCollapsed((current) => {
            const next = current.includes(id)
                ? current.filter((x) => x !== id)
                : [...current, id];
            saveCollapsed(next);
            return next;
        });

    // Eagerly prefetch routes so clicking tabs is instantaneous
    useEffect(() => {
        items.forEach((n) => {
            router.prefetch(n.href);
        });
    }, [items, router]);

    const pending = useQuery({
        queryKey: ["approvals"],
        enabled: keys.has("approvals"),
        queryFn: () =>
            unwrap(
                api.GET("/api/v1/admin/venues/pending-approval", {
                    params: { query: { page: 1, pageSize: 50 } },
                }),
            ),
        refetchInterval: 60_000,
    });
    const figures = useQuery({
        queryKey: ["dashboard-badges"],
        enabled: keys.has("dashboard"),
        queryFn: () => unwrap(api.GET("/api/v1/admin/dashboard", {})),
        refetchInterval: 120_000,
    });
    const deposits = useQuery({
        queryKey: ["admin-deposit-reviews"],
        enabled: keys.has("deposits"),
        queryFn: () =>
            unwrap(
                api.GET("/api/v1/admin/bookings/deposit-reviews", {
                    params: { query: { page: 1, pageSize: 50 } },
                }),
            ),
        refetchInterval: 60_000,
    });
    const reviews = useQuery({
        queryKey: ["admin-reviews-pending-count"],
        enabled: keys.has("approvals"),
        queryFn: () =>
            unwrap(
                api.GET("/api/v1/admin/reviews", {
                    params: { query: { status: 0, page: 1, pageSize: 1 } },
                }),
            ),
        refetchInterval: 120_000,
    });
    const chatReports = useQuery({
        queryKey: ["admin-chat-reports-badge"],
        enabled: keys.has("moderation"),
        queryFn: () =>
            unwrap<{ items: Array<{ status: string }> }>(
                adminApi.GET("/api/v1/admin/chat/reports", {
                    params: { query: { page: 1, pageSize: 100 } },
                }),
            ),
        refetchInterval: 30_000,
    });
    const openChatReports =
        chatReports.data?.items?.filter(
            (report: any) => report.status === "Open",
        ).length ?? 0;
    const badge: Record<string, number> = {
        "/approvals": pending.data?.length ?? 0,
        "/reviews": reviews.data?.pendingCount ?? 0,
        "/deposits": deposits.data?.total ?? 0,
        "/disputes": figures.data?.figures["disputes.open"] ?? 0,
        "/support": figures.data?.figures["support.open"] ?? 0,
        "/chat": openChatReports,
    };
    const isActive = (href: string) =>
        href === "/overview"
            ? pathname === "/" || pathname === "/overview"
            : pathname.startsWith(href);

    return (
        <aside
            id={onClose ? "admin-nav-drawer" : undefined}
            className={`w-[248px] shrink-0 bg-ink text-white px-4 py-6 flex flex-col gap-5 ${onClose ? "h-full overflow-y-auto" : "h-screen sticky top-0"}`}
        >
            <div className="flex items-center gap-2.5 px-2">
                <Brand />
                {onClose && (
                    <button
                        type="button"
                        onClick={onClose}
                        aria-label="إغلاق القائمة"
                        className="ms-auto w-10 h-10 rounded-[10px] bg-white/[0.08] hover:bg-white/[0.14] transition-colors flex items-center justify-center"
                    >
                        <X className="size-5" />
                    </button>
                )}
            </div>
            <nav
                aria-label="أقسام الإدارة"
                className="flex flex-col gap-3 flex-1 min-h-0 overflow-y-auto -mx-1 px-1"
            >
                {navigation.isLoading && (
                    <div className="h-40 rounded-[9px] bg-white/[0.06] animate-pulse" />
                )}
                {groups.map((group) => {
                    const holdsActive = group.items.some((n) =>
                        isActive(n.href),
                    );
                    const open =
                        !group.title ||
                        holdsActive ||
                        !collapsed.includes(group.id);
                    const waiting = group.items.reduce(
                        (sum, n) => sum + (badge[n.href] ?? 0),
                        0,
                    );
                    return (
                        <div key={group.id} className="flex flex-col gap-0.5">
                            {group.title && (
                                <button
                                    type="button"
                                    onClick={() =>
                                        !holdsActive && toggle(group.id)
                                    }
                                    aria-expanded={open}
                                    className="flex items-center gap-1.5 px-3 pb-1 text-[11px] font-bold tracking-wide text-[#8E99B3] hover:text-white transition-colors cursor-pointer"
                                >
                                    <span className="flex-1 text-start">
                                        {group.title}
                                    </span>
                                    {!open && waiting > 0 && (
                                        <span
                                            className="size-2 rounded-full bg-brand-red"
                                            aria-label="فيه حاجات مستنية"
                                        />
                                    )}
                                    <ChevronDown
                                        className={`size-3.5 transition-transform duration-150 ${open ? "" : "rotate-90"}`}
                                    />
                                </button>
                            )}
                            {open &&
                                group.items.map((n) => {
                                    const active = isActive(n.href);
                                    const isPending =
                                        pendingHref === n.href && !active;
                                    return (
                                        <Link
                                            key={n.href}
                                            href={n.href}
                                            prefetch={true}
                                            aria-current={
                                                active ? "page" : undefined
                                            }
                                            onClick={() => {
                                                if (!active) {
                                                    setPendingHref(n.href);
                                                    if (
                                                        typeof window !==
                                                        "undefined"
                                                    ) {
                                                        window.dispatchEvent(
                                                            new Event(
                                                                "malabak-nav-start",
                                                            ),
                                                        );
                                                    }
                                                }
                                                onClose?.();
                                            }}
                                            className={`group min-h-[40px] px-3 rounded-[9px] flex items-center gap-2.5 text-sm cursor-pointer transition-all duration-150 ease-out active:scale-[0.98] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-gold/70 ${
                                                active
                                                    ? "bg-white text-ink font-bold hover:text-ink shadow-xs"
                                                    : isPending
                                                      ? "bg-white/[0.16] text-white font-bold ring-1 ring-white/25"
                                                      : "text-[#D5DBE7] font-medium hover:bg-white/[0.08] hover:text-white"
                                            }`}
                                        >
                                            {n.href === "/chat" &&
                                            openChatReports > 0 ? (
                                                <BellRing
                                                    className={`size-[18px] shrink-0 transition-colors duration-150 animate-bounce ${active ? "text-brand-red" : "text-[#AEB7CA] group-hover:text-white"}`}
                                                    strokeWidth={
                                                        active ? 2.25 : 1.75
                                                    }
                                                    aria-label="بلاغات شات جديدة"
                                                />
                                            ) : (
                                                <n.icon
                                                    className={`size-[18px] shrink-0 transition-colors duration-150 ${active ? "text-brand-red" : "text-[#AEB7CA] group-hover:text-white"}`}
                                                    strokeWidth={
                                                        active ? 2.25 : 1.75
                                                    }
                                                />
                                            )}
                                            <span className="flex-1">
                                                {n.title}
                                            </span>
                                            {isPending && (
                                                <div className="w-3.5 h-3.5 rounded-full border-2 border-white/60 border-t-white animate-spin shrink-0" />
                                            )}
                                            {(badge[n.href] ?? 0) > 0 &&
                                                !isPending && (
                                                    <span className="min-w-[20px] h-5 px-1.5 rounded-[10px] bg-brand-red text-white text-[11px] font-bold flex items-center justify-center animate-scale-in">
                                                        {toArabicDigits(
                                                            badge[n.href],
                                                        )}
                                                    </span>
                                                )}
                                        </Link>
                                    );
                                })}
                        </div>
                    );
                })}
            </nav>
            <div className="mt-auto pt-3 border-t border-white/[0.12] flex flex-col gap-2.5">
                <div className="flex items-center gap-2.5 px-1">
                    <div className="w-8 h-8 rounded-full bg-brand-red text-white flex items-center justify-center font-bold text-xs shrink-0 shadow-sm">
                        {user.name.trim().charAt(0) || "م"}
                    </div>
                    <span
                        className="flex-1 min-w-0 text-[13px] font-bold text-white truncate"
                        title={user.name}
                    >
                        {user.name}
                    </span>
                </div>
                <Link
                    href="/security"
                    onClick={() => onClose?.()}
                    aria-current={
                        pathname.startsWith("/security") ? "page" : undefined
                    }
                    className={`w-full min-h-[36px] px-3 rounded-xl text-xs font-semibold flex items-center justify-center gap-2 transition-all duration-150 ${
                        pathname.startsWith("/security")
                            ? "bg-white text-ink"
                            : "bg-white/[0.08] text-[#D5DBE7] hover:bg-white/[0.14] hover:text-white"
                    }`}
                >
                    <ShieldCheck className="size-4" />
                    أمان الحساب
                </Link>
                <form action={adminLogout}>
                    <button
                        type="submit"
                        className="w-full min-h-[36px] px-3 rounded-xl bg-white/[0.08] hover:bg-[#A8261C] active:scale-[0.98] text-xs font-semibold text-[#D5DBE7] hover:text-white transition-all duration-150 flex items-center justify-center gap-2 cursor-pointer"
                    >
                        <LogOut className="size-4" />
                        تسجيل الخروج
                    </button>
                </form>
            </div>
        </aside>
    );
}

/** A visible workspace rail keeps the primary areas discoverable even when the sidebar is folded or off-screen. */
function WorkspaceRail({ pathname }: { pathname: string }) {
    const dashboard = useQuery({
        // Share the dashboard cache with SideNav so the rail never creates a duplicate request.
        queryKey: ["dashboard-badges"],
        queryFn: () => unwrap(api.GET("/api/v1/admin/dashboard", {})),
        staleTime: 60_000,
    });
    const figures = dashboard.data?.figures ?? {};
    const sections = [
        { href: "/overview", label: "نظرة عامة", icon: LayoutDashboard, count: figures["users.total"] },
        { href: "/venues", label: "الملاعب", icon: Pitch, count: figures["venues.active"] },
        { href: "/bookings", label: "الحجوزات", icon: CalendarDays, count: figures["bookings.confirmed"] },
        { href: "/users", label: "المجتمع", icon: Users, count: figures["users.total"] },
        { href: "/notification-campaigns", label: "النمو", icon: Megaphone, count: figures["notifications.sent"] },
        { href: "/accounts", label: "النظام", icon: Settings, count: undefined },
    ] as const;
    const isActive = (href: string) => href === "/overview"
        ? pathname === "/" || pathname === "/overview"
        : pathname.startsWith(href);
    return (
        <nav aria-label="المساحات الرئيسية" className="workspace-rail">
            <div className="workspace-rail__inner">
                <span className="workspace-rail__label">مساحات العمل</span>
                <div aria-label="التنقل السريع" className="workspace-rail__tabs">
                    {sections.map(({ href, label, icon: Icon, count }) => {
                        const active = isActive(href);
                        return (
                            <Link key={href} href={href} aria-current={active ? "page" : undefined} className={`workspace-rail__tab ${active ? "is-active" : ""}`}>
                                <Icon className="size-4" strokeWidth={active ? 2.4 : 1.8} />
                                <span>{label}</span>
                                {typeof count === "number" && <span className="workspace-rail__count">{toArabicDigits(count)}</span>}
                            </Link>
                        );
                    })}
                </div>
            </div>
        </nav>
    );
}

export function AdminShell({
    children,
    user,
}: {
    children: React.ReactNode;
    user: SessionUser | null;
}) {
    const pathname = usePathname() ?? "/";
    const [menuOpen, setMenuOpen] = useState(false);

    // Close the mobile drawer whenever the route changes.
    useEffect(() => setMenuOpen(false), [pathname]);

    // While the drawer is open: lock page scroll and close on Escape.
    useEffect(() => {
        if (!menuOpen) return;
        const prev = document.body.style.overflow;
        document.body.style.overflow = "hidden";
        const onKey = (e: KeyboardEvent) =>
            e.key === "Escape" && setMenuOpen(false);
        window.addEventListener("keydown", onKey);
        return () => {
            document.body.style.overflow = prev;
            window.removeEventListener("keydown", onKey);
        };
    }, [menuOpen]);

    useEffect(() => {
        if (!user && !pathname.startsWith("/login")) {
            window.location.href = `${BASE_PATH}/login?next=${encodeURIComponent(pathname)}`;
        }
    }, [user, pathname]);

    if (pathname.startsWith("/login")) return <>{children}</>;

    if (!user) {
        return (
            <div className="min-h-screen w-full flex items-center justify-center bg-[#F3F5F9]">
                <div className="w-8 h-8 rounded-full border-2 border-slate-900 border-t-transparent animate-spin" />
            </div>
        );
    }

    return (
        <SessionGate>
            <TopProgressBar />
            <div className="lg:flex min-h-screen w-full" dir="rtl">
                {/* Desktop sidebar */}
                <div className="hidden lg:flex">
                    <SideNav pathname={pathname} user={user} />
                </div>

                {/* Mobile / tablet top bar */}
                <header className="lg:hidden sticky top-0 z-40 h-14 px-4 bg-ink text-white flex items-center gap-3">
                    <button
                        type="button"
                        onClick={() => setMenuOpen(true)}
                        aria-label="فتح القائمة"
                        aria-expanded={menuOpen}
                        aria-controls="admin-nav-drawer"
                        className="w-10 h-10 -ms-1 rounded-[10px] flex items-center justify-center hover:bg-white/[0.08]"
                    >
                        <Menu className="size-[22px]" />
                    </button>
                    <Brand height="h-7" />
                </header>

                {/* Mobile / tablet drawer */}
                {menuOpen && (
                    <div
                        className="lg:hidden fixed inset-0 z-50 animate-fade-in"
                        role="dialog"
                        aria-modal="true"
                        aria-label="أقسام الإدارة"
                    >
                        <button
                            type="button"
                            aria-label="إغلاق القائمة"
                            onClick={() => setMenuOpen(false)}
                            className="absolute inset-0 bg-[rgba(10,19,48,0.55)] backdrop-blur-xs transition-opacity"
                        />
                        <div className="absolute inset-y-0 right-0 max-w-[85vw] shadow-2xl animate-slide-in-right">
                            <SideNav
                                pathname={pathname}
                                user={user}
                                onClose={() => setMenuOpen(false)}
                            />
                        </div>
                    </div>
                )}

                <main className="flex-1 min-w-0">
                    <WorkspaceRail pathname={pathname} />
                    {children}
                </main>
            </div>
        </SessionGate>
    );
}
