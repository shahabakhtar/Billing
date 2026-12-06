<script setup lang="ts">
import { Construction } from '@lucide/vue'
import { useRoute } from 'vue-router'
import PageContainer from '@/components/page/PageContainer.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Card } from '@/components/ui/card'

const route = useRoute()
</script>

<template>
  <PageContainer>
    <PageHeader :title="route.meta.title ?? ''" />
    <Card as="section" class="items-center gap-2 px-5 py-12 text-center">
      <Construction class="size-5 text-muted-foreground" aria-hidden="true" />
      <span class="text-[15px] font-medium">This page isn't built yet</span>
      <span class="max-w-md text-sm text-muted-foreground">It is designed on the canvas and comes in a later task of the roadmap.</span>
    </Card>
  </PageContainer>
</template>
