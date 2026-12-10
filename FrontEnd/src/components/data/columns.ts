/** One column of a {@link DataTable}. */
export interface DataColumn<S extends string = string> {
  /** Names the cell slot (`#cell-<key>`) and, without a slot, the row field shown. */
  key: string
  label: string
  /** The sort key the list uses for this column; set it to make the header sortable. */
  sort?: S
  /** Can be turned off in the Columns menu. */
  hideable?: boolean
  /** Hideable, and off until the admin turns it on. */
  hiddenByDefault?: boolean
  align?: 'left' | 'right'
  /** The header label is read by screen readers but not shown (e.g. a row actions column). */
  srOnly?: boolean
  /** Extra classes for this column's body cells, e.g. 'text-muted-foreground'. */
  class?: string
}
