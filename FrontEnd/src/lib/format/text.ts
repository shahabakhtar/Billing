/**
 * Up to two initials for an avatar. Pass name parts in order; empty parts are skipped and each part may hold
 * several words: initials('Ayesha', 'Raza') → "AR", initials('Mei Lin Tan') → "ML".
 * Returns an empty string when there is nothing to take letters from, so callers can chain a fallback:
 * initials(first, last) || initials(email).
 */
export function initials(...parts: (string | null | undefined)[]): string {
  return parts
    .flatMap(part => (part ?? '').trim().split(/\s+/))
    .filter(Boolean)
    .slice(0, 2)
    .map(word => word[0]!.toUpperCase())
    .join('')
}
