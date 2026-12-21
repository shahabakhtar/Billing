<script setup lang="ts">
import { computed, ref } from 'vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import UserAvatar from '@/components/display/UserAvatar.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Card } from '@/components/ui/card'
import { formatDate } from '@/lib/date'
import { useOrganizationDetail } from '../organizationDetail'

const { organization } = useOrganizationDetail()
const usersApplication = ref('all')
const planApplications = computed(() => organization.value?.applications.filter(item => item.inPlan) ?? [])
</script>

<template>
  <div v-if="organization" class="flex flex-col gap-3">
    <div role="radiogroup" aria-label="Show users of" class="flex flex-wrap gap-2" data-test="users-switch">
      <button
        v-for="option in [{ id: 'all', name: 'All' }, ...planApplications.map(item => ({ id: item.applicationId, name: item.name }))]"
        :key="option.id"
        type="button"
        role="radio"
        :aria-checked="usersApplication === option.id"
        :class="['inline-flex h-9 items-center rounded-full border px-3.5 text-sm', usersApplication === option.id ? 'border-foreground bg-foreground text-background' : 'bg-card hover:border-muted-foreground']"
        :data-test="`users-${option.id}`"
        @click="usersApplication = option.id"
      >
        {{ option.name }}
      </button>
    </div>
    <Card v-if="usersApplication === 'all'" class="gap-0 p-0">
      <ul class="m-0 flex list-none flex-col divide-y p-0">
        <li v-for="user in organization.users" :key="user.id" class="flex flex-wrap items-center gap-3 px-5 py-3.5">
          <UserAvatar :first-name="user.firstName" :last-name="user.lastName" :email="user.email" />
          <span class="flex min-w-0 flex-1 flex-col">
            <span class="text-sm font-medium">{{ user.firstName }} {{ user.lastName }}</span>
            <span class="text-[13px] text-muted-foreground">{{ user.email }}</span>
          </span>
          <LabelCapsule v-if="user.isOwner">Owner</LabelCapsule>
          <span class="text-xs text-muted-foreground">Added {{ formatDate(user.addedAt) }}</span>
        </li>
      </ul>
    </Card>
    <EmptyState v-else :title="`No ${planApplications.find(item => item.applicationId === usersApplication)?.name ?? ''} users yet`" description="Empty until T31, T32: the application’s own users are not linked to billing yet." />
    <p class="m-0 text-[13px] text-muted-foreground">Organizations have no roles in billing. Each application manages its own users and roles.</p>
  </div>
</template>
