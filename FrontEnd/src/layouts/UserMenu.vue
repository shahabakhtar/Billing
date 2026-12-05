<script setup lang="ts">
import { ChevronsUpDown, LogOut } from '@lucide/vue'
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { useAuthStore } from '@/stores/auth'

defineProps<{ collapsed?: boolean }>()

const auth = useAuthStore()
const router = useRouter()
const signingOut = ref(false)

async function signOut() {
  signingOut.value = true
  await auth.logout()
  signingOut.value = false
  await router.replace({ name: 'login' })
}
</script>

<template>
  <DropdownMenu v-if="auth.user">
    <DropdownMenuTrigger
      :aria-label="`Account menu for ${auth.user.fullName}`"
      :class="[
        'flex h-[52px] w-full items-center gap-2.5 rounded-lg px-2 text-left outline-none hover:bg-accent focus-visible:ring-3 focus-visible:ring-ring/30 aria-expanded:bg-accent',
        collapsed && 'justify-center px-0',
      ]"
    >
      <span class="flex size-[34px] shrink-0 items-center justify-center rounded-full bg-primary text-xs font-semibold text-primary-foreground">
        {{ auth.initials }}
      </span>
      <template v-if="!collapsed">
        <span class="flex min-w-0 flex-1 flex-col">
          <span class="truncate text-sm font-medium">{{ auth.user.fullName }}</span>
          <span class="truncate text-xs text-muted-foreground">{{ auth.user.email }}</span>
        </span>
        <ChevronsUpDown class="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
      </template>
    </DropdownMenuTrigger>
    <DropdownMenuContent
      :side="collapsed ? 'right' : 'top'"
      :align="collapsed ? 'end' : 'start'"
      :side-offset="8"
      class="w-[272px] rounded-xl p-1.5 shadow-pop"
    >
      <DropdownMenuLabel class="flex items-center gap-2.5 px-2.5 py-2 font-normal">
        <span class="flex size-[34px] shrink-0 items-center justify-center rounded-full bg-primary text-xs font-semibold text-primary-foreground">
          {{ auth.initials }}
        </span>
        <span class="flex min-w-0 flex-1 flex-col">
          <span class="truncate text-sm font-semibold">{{ auth.user.fullName }}</span>
          <span class="truncate text-xs text-muted-foreground">{{ auth.user.email }}</span>
        </span>
        <span v-if="auth.user.roleName" class="rounded-md border px-2 py-px text-xs font-medium text-muted-foreground">
          {{ auth.user.roleName }}
        </span>
      </DropdownMenuLabel>
      <DropdownMenuSeparator />
      <DropdownMenuItem class="gap-2.5 rounded-lg px-2.5 py-2" :disabled="signingOut" @select="signOut">
        <LogOut class="size-4" aria-hidden="true" />
        Sign out
      </DropdownMenuItem>
    </DropdownMenuContent>
  </DropdownMenu>
</template>
