import type { Metadata } from "next";
import { LandingPage } from "@/components/LandingPage";

export const metadata: Metadata = {
  title: "Mal3abk | Find and book football pitches in Egypt",
  description:
    "Find nearby football pitches, compare availability, and book through the Mal3abk app. Download it on the App Store or Google Play.",
  alternates: { canonical: "/en", languages: { ar: "/", en: "/en" } },
  openGraph: {
    title: "Mal3abk | Find and book football pitches in Egypt",
    description: "Nearby pitches, clear availability, and easier booking with Mal3abk.",
    locale: "en_US",
    type: "website",
    siteName: "Mal3abk",
    images: [{ url: "/images/app-home-screen.png", width: 1180, height: 2556, alt: "A screen from the Mal3abk app" }],
  },
  twitter: { card: "summary_large_image", title: "Mal3abk | Book a football pitch", description: "Find nearby pitches and book your next game with Mal3abk." },
};

export default function EnglishPage() {
  return <LandingPage locale="en" />;
}
