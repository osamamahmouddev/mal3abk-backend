import type { Metadata } from "next";
import "./globals.css";
import { currentUser } from "@malabak/bff/server";
import { Providers } from "@/components/Providers";
import { bffConfig } from "@/lib/bff-config";
import { AdminShell } from "@/components/AdminShell";

export const metadata: Metadata = {
  title: "ملعبك — إدارة المنصة",
  description: "لوحة إدارة منصة ملعبك",
  robots: { index: false, follow: false },
};

export default async function RootLayout({ children }: { children: React.ReactNode }) {
  const user = await currentUser(bffConfig);
  return (
    <html lang="ar" dir="rtl">
      <body>
        <Providers>
          <AdminShell user={user}>{children}</AdminShell>
        </Providers>
      </body>
    </html>
  );
}
