import { useDark, useToggle } from '@vueuse/core'

/**
 * Light or dark theme. Puts the `dark` class on <html>, remembers the choice
 * and follows the operating system until the user picks one.
 */
const isDark = useDark({ storageKey: 'billing.theme' })
const toggle = useToggle(isDark)

export function useTheme() {
  return {
    isDark,
    toggleTheme: () => toggle(),
  }
}
