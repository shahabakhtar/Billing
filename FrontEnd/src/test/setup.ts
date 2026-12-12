import { config } from '@vue/test-utils'
import { vScrollToError } from '@/directives/scrollToError'

config.global.directives = { ...config.global.directives, 'scroll-to-error': vScrollToError }
