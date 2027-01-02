import type { Metadata } from "next";
import { LandingPage } from "@/components/LandingPage";

export const metadata: Metadata = {
  title: "ملعبك | احجز ملعب كرة قدم قريب منك بسهولة",
  description:
    "اكتشف ملاعب كرة القدم القريبة، شوف المواعيد والأسعار، واحجز من تطبيق ملعبك. متاح على App Store وGoogle Play في مصر.",
  alternates: { canonical: "/", languages: { ar: "/", en: "/en" } },
  openGraph: {
    title: "ملعبك | احجز ملعب كرة قدم قريب منك بسهولة",
    description: "ملاعب قريبة، مواعيد واضحة، وحجز أسهل من تطبيق ملعبك.",
    locale: "ar_EG",
    type: "website",
    siteName: "ملعبك",
    images: [{ url: "/images/app-home-screen.png", width: 1180, height: 2556, alt: "لقطة من تطبيق ملعبك" }],
  },
  twitter: { card: "summary_large_image", title: "ملعبك | احجز ملعب كرة قدم قريب منك", description: "اكتشف ملاعب قريبة واحجز وقت لعبك من تطبيق ملعبك." },
};

export default function Page() {
  return (
    <>
      <script
        type="application/ld+json"
        dangerouslySetInnerHTML={{
          __html: JSON.stringify([
            { "@context": "https://schema.org", "@type": "Organization", name: "ملعبك", alternateName: "Mal3abk", url: "https://mal3apk.com", logo: "https://mal3apk.com/images/logo-horizontal-darkbg.png" },
            { "@context": "https://schema.org", "@type": "MobileApplication", name: "ملعبك", alternateName: "Mal3abk", operatingSystem: "iOS, Android", applicationCategory: "SportsApplication", url: "https://mal3apk.com", downloadUrl: ["https://apps.apple.com/app/id6835570535", "https://play.google.com/store/apps/details?id=com.malabak.app"], inLanguage: ["ar", "en"] },
          ]),
        }}
      />
      <LandingPage locale="ar" />
    </>
  );
}
