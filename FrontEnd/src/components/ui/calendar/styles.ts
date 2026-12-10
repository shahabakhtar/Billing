export const navClass = 'inline-flex size-8 items-center justify-center rounded-md text-muted-foreground outline-none hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/20 disabled:pointer-events-none disabled:opacity-40'

/** One day. reka-ui marks the state with data attributes; selected wins over today. */
export const dayClass = [
  'inline-flex size-[34px] items-center justify-center rounded-lg text-[13px] tabular-nums outline-none',
  'hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/20',
  'data-[today]:ring-1 data-[today]:ring-c2 data-[today]:ring-inset',
  'data-[outside-view]:text-c2',
  'data-[disabled]:pointer-events-none data-[disabled]:text-c3 data-[unavailable]:text-c3 data-[unavailable]:line-through',
  'data-[selected]:bg-primary data-[selected]:font-semibold data-[selected]:text-primary-foreground data-[selected]:ring-0 data-[selected]:hover:bg-primary',
].join(' ')

/**
 * A day in a range. The days between start and end get a soft band; the ends are filled.
 * reka-ui sets data-selected on every day of the range and data-selection-start/end on the ends.
 */
export const rangeDayClass = [
  'inline-flex h-[34px] w-full items-center justify-center rounded-lg text-[13px] tabular-nums outline-none',
  'hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/20',
  'data-[today]:ring-1 data-[today]:ring-c2 data-[today]:ring-inset',
  'data-[outside-view]:invisible',
  'data-[disabled]:pointer-events-none data-[disabled]:text-c3',
  'data-[selected]:rounded-none data-[selected]:bg-muted data-[selected]:ring-0',
  'data-[highlighted]:rounded-none data-[highlighted]:bg-muted',
  'data-[selection-start]:rounded-l-lg data-[selection-start]:bg-primary data-[selection-start]:font-semibold data-[selection-start]:text-primary-foreground',
  'data-[selection-end]:rounded-r-lg data-[selection-end]:bg-primary data-[selection-end]:font-semibold data-[selection-end]:text-primary-foreground',
  'data-[highlighted-start]:rounded-l-lg data-[highlighted-end]:rounded-r-lg',
].join(' ')
