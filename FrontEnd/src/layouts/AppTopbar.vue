<script setup lang="ts">
import { ChevronRight, Menu, Moon, Sun } from '@lucide/vue'
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { Button } from '@/components/ui/button'
import { useTheme } from '@/composables/useTheme'
import NotificationsMenu from './NotificationsMenu.vue'

const emit = defineEmits<{ 'open-nav': [] }>()

const route = useRoute()
const { isDark, toggleTheme } = useTheme()

const crumbs = computed(() => [route.meta.section, route.meta.title].filter((c): c is string => Boolean(c)))
</script>

<template>
  <header class="flex min-h-14 items-center gap-3 border-b border-line-soft px-3 py-2 md:min-h-[60px] md:px-5">
    <Button variant="ghost" size="icon" class="md:hidden" aria-label="Open menu" @click="emit('open-nav')">
      <Menu />
    </Button>

    <nav aria-label="Breadcrumb" class="flex min-w-0 items-center gap-2 text-sm text-muted-foreground">
      <template v-for="(crumb, index) in crumbs" :key="crumb">
        <template v-if="index < crumbs.length - 1">
          <span class="hidden sm:inline">{{ crumb }}</span>
          <ChevronRight class="hidden size-3.5 sm:inline" aria-hidden="true" />
        </template>
        <span v-else class="truncate font-medium text-foreground" aria-current="page">{{ crumb }}</span>
      </template>
    </nav>

    <div class="ml-auto flex items-center gap-2">
      <Button
        variant="outline"
        size="icon"
        class="rounded-full"
        :aria-label="isDark ? 'Switch to light theme' : 'Switch to dark theme'"
        @click="toggleTheme"
      >
        <Sun v-if="isDark" />
        <Moon v-else />
      </Button>
      <NotificationsMenu />
    </div>
  </header>
</template>
