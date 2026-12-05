<script setup lang="ts">
import { RouterLink } from 'vue-router'
import { Button } from '@/components/ui/button'
</script>

<template>
  <main class="flex min-h-svh flex-col items-center justify-center gap-4 p-6 text-center">
    <h1 class="text-2xl font-semibold">Page not found</h1>
    <p class="text-muted-foreground text-sm">The page you opened does not exist.</p>
    <Button as-child>
      <RouterLink to="/">Go to the start page</RouterLink>
    </Button>
  </main>
</template>
