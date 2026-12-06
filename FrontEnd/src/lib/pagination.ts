export type PageItem = number | 'gap'

/**
 * Page buttons for a pager: every page when there are few, otherwise the first, the last and the
 * pages around the current one, with gaps between: 1 … 4 5 6 … 20.
 */
export function pageItems(current: number, total: number): PageItem[] {
  if (total <= 7)
    return Array.from({ length: total }, (_, index) => index + 1)

  const pages = new Set([1, total, current - 1, current, current + 1])
  if (current <= 3)
    [2, 3, 4].forEach(page => pages.add(page))
  if (current >= total - 2)
    [total - 3, total - 2, total - 1].forEach(page => pages.add(page))

  const sorted = [...pages].filter(page => page >= 1 && page <= total).sort((a, b) => a - b)
  const items: PageItem[] = []
  for (const page of sorted) {
    const previous = items.at(-1)
    if (typeof previous === 'number' && page - previous > 1)
      items.push('gap')
    items.push(page)
  }
  return items
}
