<script setup lang="ts">
import type { OrganizationApplication, SuitesFeatureUsage, SuitesUsage } from '@/services/organizations'
import { Link2, RefreshCw } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { formatDateTime } from '@/lib/date'
import { pageError } from '@/lib/forms'
import { getSuitesUsage, syncSuites } from '@/services/organizations'

/** Every application, in the plan or not, with its link to the application and, for a linked Company Suits, its usage. */
const props = defineProps<{ organizationId: string, applications: OrganizationApplication[], canManage: boolean }>()
const emit = defineEmits<{ link: [], changed: [] }>()

const usage = ref<SuitesUsage | null>(null)
const usageError = ref<string | null>(null)
const syncing = ref(false)

const suites = computed(() => props.applications.find(application => application.canLink && application.externalOrganizationId) ?? null)

watch(() => suites.value?.externalOrganizationId, async (linkedId) => {
  usage.value = null
  usageError.value = null
  if (!linkedId) return
  try {
    usage.value = await getSuitesUsage(props.organizationId)
  }
  catch (failure) {
    usageError.value = pageError(failure, 'Couldn\'t read the usage from Company Suits.')
  }
}, { immediate: true })

function syncFailed(application: OrganizationApplication) {
  if (!application.syncFailedAt) return false
  return !application.syncedAt || application.syncFailedAt > application.syncedAt
}

function lastSynced(application: OrganizationApplication) {
  if (syncFailed(application)) return `Failed ${formatDateTime(application.syncFailedAt!)}`
  return application.syncedAt ? formatDateTime(application.syncedAt) : 'Never'
}

function limitText(feature: SuitesFeatureUsage) {
  if (!feature.inPlan) return `${feature.used} · not in the plan`
  if (feature.isUnlimited) return `${feature.used} of unlimited`
  return `${feature.used} of ${feature.included}`
}

function percent(feature: SuitesFeatureUsage) {
  if (!feature.inPlan || feature.isUnlimited || !feature.included) return 0
  return Math.min(100, Math.round((feature.used / feature.included) * 100))
}

function note(application: OrganizationApplication) {
  if (!application.canLink) return `${application.name} is not connected to billing yet, so it can’t be linked.`
  if (application.externalOrganizationId) return 'Sync now sends the plan, status and limits to Company Suits again. Company Suits also reads them every day.'
  if (!application.inPlan) return 'The plan doesn’t include it, so there is nothing to send. Move to a plan with it first.'
  return 'Link it to its organization in Company Suits to send the plan’s limits there and see its usage here.'
}

async function syncNow() {
  if (syncing.value) return
  syncing.value = true
  try {
    await syncSuites(props.organizationId)
    toast.success('Company Suits has the plan and limits again.')
  }
  catch (failure) {
    const message = pageError(failure, 'Couldn\'t sync with Company Suits. Please try again.')
    if (message) toast.error(message)
  }
  finally {
    syncing.value = false
    emit('changed')
  }
}
</script>

<template>
  <div class="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
    <Card v-for="application in applications" :key="application.applicationId" class="gap-4 p-5" :data-test="`application-${application.name}`">
      <span class="flex items-center justify-between gap-2">
        <span class="text-base font-semibold">{{ application.name }}</span>
        <span class="inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs" data-test="in-plan">
          <StatusDot :tone="application.inPlan ? 'success' : 'neutral'" />
          {{ application.inPlan ? 'In the plan' : 'Not in the plan' }}
        </span>
      </span>

      <dl class="m-0 flex flex-col gap-2.5 text-[13px]">
        <div class="flex flex-col gap-0.5">
          <dt class="text-xs text-muted-foreground">Organization in {{ application.canLink ? 'Company Suits' : application.name }}</dt>
          <dd v-if="application.externalOrganizationId" class="m-0 font-mono text-xs break-all" data-test="external-id">{{ application.externalOrganizationId }}</dd>
          <dd v-else class="m-0 text-muted-foreground">{{ application.canLink ? 'Not linked' : 'Not connected yet' }}</dd>
          <dd v-if="application.linkedAt" class="m-0 text-xs text-muted-foreground">Linked {{ formatDateTime(application.linkedAt) }}</dd>
        </div>
        <div v-if="application.canLink" class="flex flex-col gap-0.5">
          <dt class="text-xs text-muted-foreground">Last synced</dt>
          <dd :class="['m-0', syncFailed(application) ? 'text-danger' : application.syncedAt ? '' : 'text-muted-foreground']" data-test="last-synced">{{ lastSynced(application) }}</dd>
        </div>
      </dl>

      <AppAlert v-if="application.externalOrganizationId && syncFailed(application)" variant="danger" title="Company Suits didn’t answer" data-test="sync-failed">
        The link is saved, but the plan and limits weren’t sent. Sync now tries again, and Company Suits also picks them up in its daily sync.
      </AppAlert>

      <template v-if="application === suites">
        <p v-if="usageError" class="m-0 text-[13px] text-muted-foreground" data-test="usage-error">{{ usageError }}</p>
        <ul v-else-if="usage" class="m-0 flex list-none flex-col gap-3 p-0 text-[13px]" data-test="usage">
          <li v-for="feature in usage.features" :key="feature.applicationFeatureId" class="flex flex-col gap-1.5">
            <span class="flex justify-between gap-2"><span class="font-medium">{{ feature.name }}</span><span class="tabular-nums">{{ limitText(feature) }}</span></span>
            <span class="h-1.5 overflow-hidden rounded-full bg-muted"><span class="block h-full rounded-full bg-foreground" :style="{ width: `${percent(feature)}%` }" /></span>
            <span v-if="feature.max != null && feature.max !== feature.included" class="text-xs text-muted-foreground">Up to {{ feature.max }} with extras</span>
          </li>
        </ul>
      </template>

      <div class="mt-auto flex flex-col items-start gap-2.5 border-t pt-3.5">
        <p class="m-0 text-xs text-muted-foreground">{{ note(application) }}</p>
        <Button
          v-if="canManage && application.canLink && !application.externalOrganizationId"
          :disabled="!application.inPlan"
          data-test="link-suites"
          @click="emit('link')"
        >
          <Link2 class="size-4" aria-hidden="true" />Link to Company Suits
        </Button>
        <Button v-if="canManage && application.canLink && application.externalOrganizationId" variant="outline" :disabled="syncing" data-test="sync-suites" @click="syncNow">
          <RefreshCw class="size-4" aria-hidden="true" />{{ syncing ? 'Syncing…' : 'Sync now' }}
        </Button>
      </div>
    </Card>
  </div>
</template>
