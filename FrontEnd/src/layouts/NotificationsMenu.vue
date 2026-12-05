<script setup lang="ts">
import { Bell, BellOff } from '@lucide/vue'
import { computed } from 'vue'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'

/**
 * Notification bell and panel. The backend has no notifications feed yet, so the
 * panel shows its empty state; the unread count and list plug in here when it does.
 */
const unread = computed(() => 0)
const label = computed(() => unread.value ? `Notifications, ${unread.value} unread` : 'Notifications')
</script>

<template>
  <Popover>
    <PopoverTrigger as-child>
      <Button variant="outline" size="icon" class="relative rounded-full aria-expanded:border-foreground" :aria-label="label">
        <Bell />
        <span
          v-if="unread"
          class="tabular absolute -top-1.5 -right-1.5 flex h-[18px] min-w-[18px] items-center justify-center rounded-full border-2 border-card bg-primary px-1 text-[11px] font-semibold text-primary-foreground"
          aria-hidden="true"
        >{{ unread }}</span>
      </Button>
    </PopoverTrigger>
    <PopoverContent align="end" :side-offset="8" class="w-[min(384px,calc(100vw-16px))] rounded-xl p-0 shadow-pop">
      <div class="flex items-center justify-between gap-2 px-4 pt-3.5 pb-2.5">
        <h2 class="text-[15px] font-semibold">
          Notifications
        </h2>
      </div>
      <div class="flex flex-col items-center gap-2 border-t border-line-soft px-5 py-10 text-center">
        <BellOff class="size-5 text-muted-foreground" aria-hidden="true" />
        <span class="text-sm font-medium">You're all caught up</span>
        <span class="text-[13px] text-muted-foreground">New payments, overdue invoices and admin changes show up here.</span>
      </div>
    </PopoverContent>
  </Popover>
</template>
