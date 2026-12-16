<script setup lang="ts">
import UserAvatar from './UserAvatar.vue'

/** A person in a list: avatar, name (with a "You" tag for the signed-in admin) and email underneath. */
withDefaults(defineProps<{
  name: string
  email?: string | null
  firstName?: string | null
  lastName?: string | null
  avatar?: string | null
  /** Fills the circle when there is no photo. Empty means the plain black or light tile. */
  color?: string | null
  /** This is the signed-in admin. */
  you?: boolean
}>(), { email: '', firstName: '', lastName: '', avatar: '', color: '' })
</script>

<template>
  <div class="flex min-w-0 items-center gap-3">
    <UserAvatar :src="avatar" :color="color" :first-name="firstName" :last-name="lastName" :email="email" />
    <div class="flex min-w-0 flex-col">
      <span class="flex items-center gap-2 font-medium">
        <span class="truncate">{{ name }}</span>
        <span v-if="you" class="rounded-md border px-2 py-px text-xs font-medium text-muted-foreground">You</span>
      </span>
      <span v-if="email" class="truncate text-[13px] text-muted-foreground">{{ email }}</span>
    </div>
  </div>
</template>
