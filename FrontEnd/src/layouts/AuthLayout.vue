<script setup lang="ts">
import { Moon, Sun } from '@lucide/vue'
import BrandMark from '@/components/BrandMark.vue'
import { Button } from '@/components/ui/button'
import { useTheme } from '@/composables/useTheme'

const { isDark, toggleTheme } = useTheme()
</script>

<!-- The frame around the signed-out pages (sign in, account locked): brand, theme switch, one centred card. -->
<template>
  <div class="flex min-h-svh flex-col bg-background p-4">
    <header class="flex items-center justify-between gap-3 px-2 py-1">
      <div class="flex items-center gap-2.5">
        <BrandMark class="size-[26px]" />
        <span class="text-[17px] font-semibold">Billing</span>
      </div>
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
    </header>

    <main class="flex flex-1 flex-col items-center justify-center py-8">
      <slot />
    </main>

    <footer class="py-2 text-center text-[13px] text-muted-foreground">
      Billing admin portal
    </footer>
  </div>
</template>
