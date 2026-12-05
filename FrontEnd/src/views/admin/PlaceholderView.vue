<script setup lang="ts">
import { Construction } from '@lucide/vue'
import { useRoute } from 'vue-router'

const route = useRoute()
</script>

<template>
  <div class="flex w-full max-w-[1240px] flex-col gap-5 px-4 pt-4 pb-8 md:px-7 md:pt-6 md:pb-10">
    <h1 class="text-[22px] font-semibold tracking-[-0.015em] md:text-[26px]">
      {{ route.meta.title }}
    </h1>
    <section class="flex flex-col items-center gap-2 rounded-xl border bg-card px-5 py-12 text-center shadow-xs">
      <Construction class="size-5 text-muted-foreground" aria-hidden="true" />
      <span class="text-[15px] font-medium">This page isn't built yet</span>
      <span class="max-w-md text-sm text-muted-foreground">It is designed on the canvas and comes in a later task of the roadmap.</span>
    </section>
  </div>
</template>
