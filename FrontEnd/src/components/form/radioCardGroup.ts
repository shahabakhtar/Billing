import type { ComputedRef, InjectionKey } from 'vue'

/** What a RadioCardGroup tells its cards: the error line's id while the group is invalid, else undefined. */
export const radioCardGroupKey: InjectionKey<{ errorId: ComputedRef<string | undefined> }> = Symbol('radioCardGroup')
