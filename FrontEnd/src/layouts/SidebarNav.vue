<script setup lang="ts">
import { PanelLeftClose, PanelLeftOpen } from '@lucide/vue'
import { computed } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import BrandMark from '@/components/BrandMark.vue'
import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import { visibleNavigation } from './navigation'
import UserMenu from './UserMenu.vue'

const props = defineProps<{
  collapsed?: boolean
  /** Shows the collapse button (desktop only; the phone drawer has its own close button). */
  collapsible?: boolean
}>()

const emit = defineEmits<{
  'toggle-collapse': []
  'navigate': []
}>()

const auth = useAuthStore()
const route = useRoute()
const groups = computed(() => visibleNavigation(auth.can))

// Pages under an item (/admin/roles/123) keep it highlighted; Overview (/admin) only matches itself.
function isCurrent(to: string, exact: boolean) {
  return to === '/admin' ? exact : route.path === to || route.path.startsWith(`${to}/`)
}

function linkClass(active: boolean) {
  return [
    'flex h-9 items-center gap-2.5 overflow-hidden whitespace-nowrap rounded-lg border px-2.5 text-sm outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/30',
    props.collapsed && 'justify-center px-0',
    active
      ? 'border-border bg-card font-medium text-foreground shadow-xs'
      : 'border-transparent text-muted-foreground hover:bg-accent hover:text-foreground',
  ]
}
</script>

<template>
  <div class="flex h-full flex-col gap-[18px] px-3 py-3.5">
    <div :class="['flex h-10 items-center gap-2.5', collapsed ? 'justify-center' : 'px-2']">
      <BrandMark class="size-[26px]" />
      <span v-if="!collapsed" class="text-[17px] font-semibold">Billing</span>
      <Button
        v-if="collapsible && !collapsed"
        variant="ghost"
        size="icon-sm"
        class="ml-auto text-muted-foreground"
        aria-label="Collapse sidebar"
        @click="emit('toggle-collapse')"
      >
        <PanelLeftClose />
      </Button>
    </div>

    <Tooltip v-if="collapsible && collapsed">
      <TooltipTrigger as-child>
        <Button variant="ghost" class="h-9 w-full text-muted-foreground" aria-label="Expand sidebar" @click="emit('toggle-collapse')">
          <PanelLeftOpen />
        </Button>
      </TooltipTrigger>
      <TooltipContent side="right">
        Expand sidebar
      </TooltipContent>
    </Tooltip>

    <nav aria-label="Main" class="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto">
      <div v-for="(group, index) in groups" :key="group.title ?? index" class="flex flex-col gap-0.5">
        <span v-if="group.title && !collapsed" class="px-2.5 pb-1 text-xs text-muted-foreground">{{ group.title }}</span>
        <RouterLink
          v-for="item in group.items"
          :key="item.to"
          v-slot="{ href, navigate, isExactActive }"
          :to="item.to"
          custom
        >
          <Tooltip :disabled="!collapsed">
            <TooltipTrigger as-child>
              <a
                :href="href"
                :class="linkClass(isCurrent(item.to, isExactActive))"
                :aria-current="isCurrent(item.to, isExactActive) ? 'page' : undefined"
                :aria-label="collapsed ? item.label : undefined"
                @click="navigate($event); emit('navigate')"
              >
                <component :is="item.icon" class="size-[18px] shrink-0" aria-hidden="true" />
                <span v-if="!collapsed">{{ item.label }}</span>
              </a>
            </TooltipTrigger>
            <TooltipContent side="right">
              {{ item.label }}
            </TooltipContent>
          </Tooltip>
        </RouterLink>
      </div>
    </nav>

    <UserMenu :collapsed="collapsed" />
  </div>
</template>
