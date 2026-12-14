export type FileKind = 'image' | 'pdf' | 'other'

/** What a file can be shown as, from its content type, or from its name when the type says nothing. */
export function fileKind(name: string, type = ''): FileKind {
  if (type.startsWith('image/') || /\.(?:jpe?g|png|gif|webp|bmp)$/i.test(name)) return 'image'
  if (type === 'application/pdf' || /\.pdf$/i.test(name)) return 'pdf'
  return 'other'
}
