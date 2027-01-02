import type { Metadata, Viewport } from "next";
import localFont from "next/font/local";
import "./globals.css";
import { LandingAnalytics } from "@/components/LandingAnalytics";

const arabic = localFont({
  src: [
    { path: "./fonts/ibm-plex-sans-arabic-arabic-400-normal.woff2", weight: "400", style: "normal" },
    { path: "./fonts/ibm-plex-sans-arabic-arabic-500-normal.woff2", weight: "500", style: "normal" },
    { path: "./fonts/ibm-plex-sans-arabic-arabic-600-normal.woff2", weight: "600", style: "normal" },
    { path: "./fonts/ibm-plex-sans-arabic-arabic-700-normal.woff2", weight: "700", style: "normal" },
  ],
  display: "swap",
  variable: "--font-arabic",
});

const description =
  "التطبيق نزل. شوف المواعيد الفاضية في الملاعب اللي جنبك، ادفع العربون بفودافون كاش أو إنستاباي، وخلّي فريقك كله في مكان واحد.";

export const metadata: Metadata = {
  metadataBase: new URL("https://mal3apk.com"),
  title: { default: "ملعبك | احجز ملعب كرة قدم قريب منك بسهولة", template: "%s" },
  description,
  applicationName: "ملعبك",
  alternates: { canonical: "/", languages: { ar: "/", en: "/en" } },
  robots: { index: true, follow: true, googleBot: { index: true, follow: true, "max-image-preview": "large", "max-snippet": -1, "max-video-preview": -1 } },
  keywords: [
    "حجز ملاعب كرة قدم",
    "حجز ملعب خماسي",
    "ملاعب قريبة مني",
    "ملاعب كرة قدم في مصر",
    "ملعبك",
    "football pitch booking Egypt",
    "book a football pitch",
    "Mal3abk",
  ],
  openGraph: {
    title: "ملعبك — التطبيق نزل، احجز ملعبك في دقيقة",
    description,
    locale: "ar_EG",
    type: "website",
    siteName: "ملعبك",
  },
  twitter: {
    card: "summary",
    title: "ملعبك — التطبيق نزل، احجز ملعبك في دقيقة",
    description,
  },
};

export const viewport: Viewport = {
  themeColor: "#07151B",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="ar" dir="rtl" className={arabic.variable}>
      <body>
        {children}
        <LandingAnalytics />
      </body>
    </html>
  );
}
