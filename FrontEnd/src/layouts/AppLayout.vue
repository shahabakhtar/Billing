<script setup lang="ts">
import { useLocalStorage } from '@vueuse/core'
import { computed, ref, watch } from 'vue'
import { RouterView, useRoute } from 'vue-router'
import PageContainer from '@/components/page/PageContainer.vue'
import { Sheet, SheetContent, SheetDescription, SheetTitle } from '@/components/ui/sheet'
import AppTopbar from './AppTopbar.vue'
import SidebarNav from './SidebarNav.vue'

const collapsed = useLocalStorage('billing.sidebar.collapsed', false)
const navOpen = ref(false)
const route = useRoute()

// Nested tab routes change route.name. Key the admin page, not the tab, so the record stays loaded.
const pageKey = computed(() => {
  const page = route.matched[1]
  const id = typeof route.params.id === 'string' ? route.params.id : ''
  return page ? `${page.path}:${id}` : String(route.name ?? route.path)
})

// Close the phone drawer after moving to another page.
watch(() => route.fullPath, () => {
  navOpen.value = false
})
</script>

<template>
  <div class="flex min-h-svh bg-background">
    <aside
      aria-label="Main navigation"
      :class="[
        'sticky top-0 hidden h-svh shrink-0 transition-[width] duration-200 md:block',
        collapsed ? 'w-[72px]' : 'w-[248px]',
      ]"
    >
      <SidebarNav :collapsed="collapsed" collapsible @toggle-collapse="collapsed = !collapsed" />
    </aside>

    <Sheet v-model:open="navOpen">
      <SheetContent side="left" class="w-[280px] bg-background p-0 sm:max-w-[280px]">
        <SheetTitle class="sr-only">
          Main navigation
        </SheetTitle>
        <SheetDescription class="sr-only">
          Pages of the Billing admin portal
        </SheetDescription>
        <SidebarNav @navigate="navOpen = false" />
      </SheetContent>
    </Sheet>

    <div class="flex min-w-0 flex-1 flex-col bg-card md:my-2 md:mr-2 md:rounded-2xl md:border">
      <AppTopbar @open-nav="navOpen = true" />
      <main class="flex-1">
        <PageContainer>
          <RouterView :key="pageKey" />
        </PageContainer>
      </main>
    </div>
  </div>
</template>
