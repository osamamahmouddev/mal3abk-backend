/** The quick points a player can tick on a venue review, as the API names them. */
export const REVIEW_TAGS: Record<string, { label: string; good: boolean }> = {
  good_surface: { label: "أرضية كويسة", good: true },
  good_lighting: { label: "إضاءة كويسة", good: true },
  clean: { label: "نضيف", good: true },
  friendly_staff: { label: "تعامل محترم", good: true },
  on_time: { label: "في المعاد", good: true },
  bad_surface: { label: "الأرضية وحشة", good: false },
  poor_lighting: { label: "الإضاءة ضعيفة", good: false },
  not_clean: { label: "مش نضيف", good: false },
  rude_staff: { label: "تعامل وحش", good: false },
  late_start: { label: "اتأخروا", good: false },
};

export const stars = (n: number) => "★".repeat(n) + "☆".repeat(Math.max(0, 5 - n));
