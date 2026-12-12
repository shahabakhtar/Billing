<script setup lang="ts">
import type { AvailabilityStatus } from '@/components/form/AvailabilityInput.vue'
import type { CatalogApplication, PlanDetails, PublishCheck } from '@/services/plans'
import type { Region } from '@/services/regions'
import type { FormErrors, PlanForm, PriceForm, StepKey } from '../planForm'
import { Check, ChevronLeft, Clock, LoaderCircle } from '@lucide/vue'
import { computed, nextTick, ref, watch } from 'vue'
import { onBeforeRouteLeave, RouterLink, useRoute, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { formatDate, formatDateTime } from '@/lib/date'
import { pageError as pageMessage } from '@/lib/forms'
import { Permissions } from '@/lib/permissions'
import {
  cancelScheduledPublish,
  createPlan,
  deletePlan,
  getPlan,
  getPlanCatalog,
  getPublishCheck,
  publishPlan,
  schedulePublish,
  switchPlanOn,
  switchPriceOn,
  updatePlan,
} from '@/services/plans'
import { listRegions } from '@/services/regions'
import { useAuthStore } from '@/stores/auth'
import PlanApplicationsStep from '../components/steps/PlanApplicationsStep.vue'
import PlanBasicsStep from '../components/steps/PlanBasicsStep.vue'
import PlanBillingStep from '../components/steps/PlanBillingStep.vue'
import PlanPricesStep from '../components/steps/PlanPricesStep.vue'
import PriceSwitchOffDialog from '../components/dialogs/PriceSwitchOffDialog.vue'
import SchedulePublishDialog from '../components/dialogs/SchedulePublishDialog.vue'
import SwitchPlanOffDialog from '../components/dialogs/SwitchPlanOffDialog.vue'
import { emptyForm, formFromPlan, stepFromCheck, stepFromErrorKey, steps, stepSummary, toRequest, validateStep } from '../planForm'

/**
 * Creates a plan, or shows and edits one, in four steps. On a draft, moving to a later step saves the whole plan
 * once the current step is valid; the last step publishes it. A published plan saves with "Save changes" instead.
 */
const props = defineProps<{ id?: string }>()

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()

const catalog = ref<CatalogApplication[]>([])
const regions = ref<Region[]>([])
const plan = ref<PlanDetails | null>(null)
const form = ref<PlanForm | null>(null)
const check = ref<PublishCheck | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)
const saving = ref(false)
const pageError = ref<string | null>(null)
const errors = ref<Partial<Record<StepKey, FormErrors>>>({})
const stepAlerts = ref<Partial<Record<StepKey, string>>>({})
const nameStatus = ref<AvailabilityStatus>('idle')
const codeStatus = ref<AvailabilityStatus>('idle')
const savedSnapshot = ref('')
const savedAt = ref<Date | null>(null)
const publishTried = ref(false)
const furthest = ref(0)

const isStep = (value: unknown): value is StepKey => steps.some(step => step.key === value)
const step = ref<StepKey>(isStep(route.query.step) ? route.query.step : 'basics')
const stepIndex = computed(() => steps.findIndex(item => item.key === step.value))

const published = computed(() => plan.value?.currentVersion.status === 'Published')
const isDraft = computed(() => !published.value)
const canSave = computed(() => auth.can(plan.value ? Permissions.PlansUpdate : Permissions.PlansCreate))
const canPublish = computed(() => auth.can(Permissions.PlansPublish))
const readonly = computed(() => !canSave.value)
const canDelete = computed(() => !!plan.value && isDraft.value && !plan.value.hasSubscriptions && auth.can(Permissions.PlansDelete))
const scheduledAt = computed(() => plan.value?.currentVersion.publishScheduledAt ?? null)

const snapshot = () => form.value ? JSON.stringify(toRequest(form.value, { published: published.value })) : ''
const dirty = computed(() => !!form.value && snapshot() !== savedSnapshot.value)

async function load() {
  loading.value = true
  loadError.value = null
  try {
    const [apps, regionPage, details] = await Promise.all([
      getPlanCatalog(),
      listRegions({ search: '', filters: {}, sort: 'created', dir: 'asc', page: 1, size: 100 }),
      props.id ? getPlan(props.id) : Promise.resolve(null),
    ])
    catalog.value = apps
    regions.value = regionPage.items
    show(details)
  }
  catch (failure) {
    loadError.value = pageMessage(failure, 'Couldn\'t load the plan. Please try again.') ?? 'Couldn\'t load the plan. Please try again.'
  }
  finally {
    loading.value = false
  }
}

function show(details: PlanDetails | null) {
  plan.value = details
  if (details) furthest.value = steps.length - 1
  form.value = details ? formFromPlan(details, catalog.value) : emptyForm(catalog.value)
  savedSnapshot.value = snapshot()
  void loadCheck()
}

async function loadCheck() {
  check.value = null
  if (!plan.value || published.value) return
  try {
    check.value = await getPublishCheck(plan.value.id)
  }
  catch {
    check.value = null
  }
}

async function reload() {
  if (!plan.value) return
  try {
    show(await getPlan(plan.value.id))
  }
  catch (failure) {
    pageError.value = pageMessage(failure, 'Couldn\'t reload the plan. Please try again.')
  }
}

watch(() => props.id, (id, old) => {
  if (id !== old && id !== plan.value?.id) void load()
})
void load()

watch(step, (value) => {
  if (route.query.step !== value) void router.replace({ query: { ...route.query, step: value } })
})

/** Checks one step, shows its errors, and moves focus to the first one. */
async function validate(key: StepKey, focus = true) {
  if (!form.value) return false
  const found = validateStep(key, form.value, regions.value)
  if (key === 'basics' && nameStatus.value === 'taken') found['plan-name'] = 'Choose another name.'
  if (key === 'basics' && codeStatus.value === 'taken') found['plan-code'] = 'Choose another code.'
  errors.value = { ...errors.value, [key]: found }
  const first = Object.keys(found)[0]
  if (!first) return true
  if (focus) {
    step.value = key
    await nextTick()
    const field = document.getElementById(first)
    field?.scrollIntoView({ block: 'center', behavior: 'smooth' })
    field?.focus({ preventScroll: true })
  }
  return false
}

/** Shows a refused save on the step it belongs to. Answers whether it was a field or step error. */
function showServerError(failure: unknown) {
  if (!(failure instanceof ApiError)) {
    pageError.value = 'Something went wrong. Please try again.'
    return
  }
  const keyed = failure.errors.find(item => item.key)
  const key = String(keyed?.key ?? '').toLowerCase()
  if (key === 'rowversion') {
    pageError.value = 'Someone else changed this plan while you were editing. Reload the page to see their changes.'
    return
  }
  const target = stepFromErrorKey[key]
  if (!target) {
    pageError.value = pageMessage(failure)
    return
  }
  const message = keyed?.message ?? failure.message
  if (key === 'name' || key === 'code')
    errors.value = { ...errors.value, [target]: { ...errors.value[target], [`plan-${key}`]: message } }
  else
    stepAlerts.value = { ...stepAlerts.value, [target]: message }
  furthest.value = Math.max(furthest.value, steps.findIndex(item => item.key === target))
  step.value = target
}

/** The steps a save checks: a published plan's applications are locked. */
const stepsToCheck = computed<StepKey[]>(() => published.value ? ['basics', 'billing', 'prices'] : steps.map(item => item.key))

async function validateAll() {
  for (const key of stepsToCheck.value) {
    if (!await validate(key)) return false
  }
  return true
}

/**
 * Saves the whole plan once every step is valid: a new plan is created as a draft, a draft is replaced, and a
 * published plan saves its basics and new or changed prices. A new plan's page moves to its address unless
 * `stay` is set, and the save is announced unless `quiet` is set (publishing and scheduling show their own toast instead).
 */
async function savePlan(stay = false, quiet = false) {
  if (!form.value || !canSave.value || !await validateAll()) return false
  saving.value = true
  pageError.value = null
  stepAlerts.value = {}
  try {
    const request = toRequest(form.value, { published: published.value, rowVersion: plan.value?.rowVersion })
    const created = !plan.value
    const saved = plan.value ? await updatePlan(plan.value.id, request) : await createPlan(request)
    show(saved)
    savedAt.value = new Date()
    if (!quiet) toast.success(created ? `${saved.name} saved as a draft` : 'Changes saved')
    if (created && !stay) await router.replace({ name: 'plan-edit', params: { id: saved.id }, query: { step: step.value } })
    return true
  }
  catch (failure) {
    showServerError(failure)
    return false
  }
  finally {
    saving.value = false
  }
}

/** Next checks the current step; nothing is saved until Save changes or Publish. */
async function goTo(target: StepKey) {
  if (saving.value || target === step.value) return
  const forward = steps.findIndex(item => item.key === target) > stepIndex.value
  if (forward && !await validate(step.value)) return
  furthest.value = Math.max(furthest.value, steps.findIndex(item => item.key === target))
  step.value = target
}

const next = computed(() => steps[stepIndex.value + 1])
const previous = computed(() => steps[stepIndex.value - 1])

async function publish() {
  const created = !plan.value
  const savedFirst = created || dirty.value
  if (savedFirst && !await savePlan(true, true)) return
  if (!plan.value) return
  saving.value = true
  pageError.value = null
  publishTried.value = true
  try {
    show(await publishPlan(plan.value.id, plan.value.rowVersion))
    toast.success(`${plan.value!.name} is published and on sale`)
  }
  catch (failure) {
    // The save before publishing went through, so say so: the plan stays a draft.
    if (savedFirst) toast.success(created ? `${plan.value!.name} saved as a draft` : 'Changes saved')
    await loadCheck()
    if (!check.value?.problems.length) showServerError(failure)
  }
  finally {
    saving.value = false
  }
  if (created) await moveToSavedPlan()
}

/** A plan created on the new-plan page moves to its own address. */
async function moveToSavedPlan() {
  if (route.name === 'plan-create' && plan.value)
    await router.replace({ name: 'plan-edit', params: { id: plan.value.id }, query: { step: step.value } })
}

const scheduleOpen = ref(false)
const scheduleError = ref<string | null>(null)

async function openSchedule() {
  if ((!plan.value || dirty.value) && !await savePlan(true, true)) return
  scheduleError.value = null
  scheduleOpen.value = true
}

async function schedule(publishAt: string) {
  if (!plan.value) return
  saving.value = true
  scheduleError.value = null
  try {
    await schedulePublish(plan.value.id, publishAt, plan.value.rowVersion)
    scheduleOpen.value = false
    toast.success(`${plan.value.name} will be published on ${formatDateTime(publishAt)}`)
    await reload()
    await moveToSavedPlan()
  }
  catch (failure) {
    scheduleError.value = pageMessage(failure, 'Couldn\'t schedule the plan. Please try again.')
  }
  finally {
    saving.value = false
  }
}

async function cancelSchedule() {
  if (!plan.value) return
  saving.value = true
  try {
    await cancelScheduledPublish(plan.value.id, plan.value.rowVersion)
    toast.success('Schedule cancelled. The plan stays a draft.')
    await reload()
  }
  catch (failure) {
    showServerError(failure)
  }
  finally {
    saving.value = false
  }
}

const switchOffOpen = ref(false)

async function turnOn() {
  if (!plan.value) return
  saving.value = true
  pageError.value = null
  try {
    show(await switchPlanOn(plan.value.id, plan.value.rowVersion))
    toast.success(`${plan.value!.name} is on sale again`)
  }
  catch (failure) {
    pageError.value = pageMessage(failure, 'Couldn\'t switch the plan on. Please try again.')
  }
  finally {
    saving.value = false
  }
}

const priceOff = ref<PriceForm | null>(null)
const priceLabel = (price: PriceForm | null) => {
  if (!price) return ''
  const region = regions.value.find(item => item.id === price.regionId)
  const gateway = region?.gateways.find(item => item.gatewayId === price.gatewayId)
  return `${region?.name ?? 'region'} ${gateway?.name ?? ''}`.trim()
}

async function priceOn(price: PriceForm) {
  if (!plan.value || !price.priceId) return
  try {
    await switchPriceOn(plan.value.id, price.priceId, plan.value.rowVersion)
    toast.success(`${priceLabel(price)} price switched on`)
    await reload()
  }
  catch (failure) {
    pageError.value = pageMessage(failure, 'Couldn\'t switch the price on. Please try again.')
  }
}

const problemsShown = computed(() => publishTried.value && isDraft.value && !!check.value?.problems.length)

function stepState(key: StepKey) {
  if (key === step.value) return 'current'
  if (Object.keys(errors.value[key] ?? {}).length || stepAlerts.value[key]) return 'error'
  if (problemsShown.value && check.value!.problems.some(problem => stepFromCheck[problem.step] === key)) return 'error'
  const index = steps.findIndex(item => item.key === key)
  if (form.value && index <= furthest.value && !Object.keys(validateStep(key, form.value, regions.value)).length) return 'done'
  return 'todo'
}

// Once a step shows errors, they clear as the admin fixes them.
watch(form, (value) => {
  if (!value) return
  for (const key of Object.keys(errors.value) as StepKey[]) {
    if (Object.keys(errors.value[key] ?? {}).length)
      errors.value = { ...errors.value, [key]: validateStep(key, value, regions.value) }
  }
}, { deep: true })

const deleteOpen = ref(false)
const deleteError = ref<string | null>(null)

async function removeDraft() {
  if (!plan.value) return
  saving.value = true
  deleteError.value = null
  try {
    await deletePlan(plan.value.id, plan.value.rowVersion)
    toast.success(`${plan.value.name} deleted`)
    savedSnapshot.value = snapshot()
    deleteOpen.value = false
    await router.push({ name: 'plans' })
  }
  catch (failure) {
    deleteError.value = pageMessage(failure, 'Couldn\'t delete the plan. Please try again.')
  }
  finally {
    saving.value = false
  }
}

const savedText = computed(() => {
  const when = savedAt.value ?? (plan.value ? new Date(plan.value.updatedAt ?? plan.value.createdAt) : null)
  return when ? `Draft saved at ${when.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}` : ''
})

onBeforeRouteLeave(() => {
  if (!dirty.value || saving.value) return true
  return window.confirm('You have changes that aren\'t saved. Leave without saving them?')
})
</script>

<template>
  <div class="flex flex-col gap-5">
    <div v-if="loading" class="flex flex-col gap-5" role="status" aria-label="Loading the plan" data-test="plan-loading">
      <div class="flex flex-wrap items-end justify-between gap-3">
        <div class="flex flex-col gap-2.5">
          <Skeleton class="h-3.5 w-16" />
          <Skeleton class="h-7 w-56" />
          <Skeleton class="h-4 w-44" />
        </div>
        <Skeleton class="h-[38px] w-32 rounded-lg" />
      </div>
      <Card class="gap-0 overflow-clip p-0">
        <div class="flex border-b">
          <div v-for="item in 4" :key="item" class="flex flex-1 items-center gap-3 px-3 py-4 md:px-5">
            <Skeleton class="size-6.5 shrink-0 rounded-full" />
            <div class="hidden flex-1 flex-col gap-1.5 md:flex">
              <Skeleton class="h-3.5 w-24" />
              <Skeleton class="h-3 w-32" />
            </div>
          </div>
        </div>
        <div class="flex flex-col gap-6 p-5 md:p-6">
            <div v-for="section in 2" :key="section" class="grid gap-4 border-t pt-6 first:border-t-0 first:pt-0 md:grid-cols-[minmax(200px,280px)_1fr] md:gap-10">
              <div class="flex flex-col gap-2">
                <Skeleton class="h-4 w-36" />
                <Skeleton class="h-3 w-52" />
              </div>
              <div class="flex flex-col gap-4">
                <div v-for="field in 2" :key="field" class="flex flex-col gap-2">
                  <Skeleton class="h-3.5 w-20" />
                  <Skeleton class="h-10 w-full rounded-lg" />
                </div>
              </div>
            </div>
        </div>
        <div class="flex justify-end border-t px-5 py-4 md:px-6">
          <Skeleton class="h-[38px] w-32 rounded-lg" />
        </div>
      </Card>
    </div>

    <AppAlert v-else-if="loadError" variant="danger" :title="loadError">
      <template #action>
        <Button variant="outline" size="sm" @click="load">Try again</Button>
      </template>
    </AppAlert>

    <template v-else-if="form">
      <div class="flex flex-wrap items-end justify-between gap-3">
        <div>
          <RouterLink :to="plan ? { name: 'plan', params: { id: plan.id } } : { name: 'plans' }" class="mb-2 inline-flex items-center gap-1.5 text-[13px] text-muted-foreground hover:text-foreground">
            <ChevronLeft class="size-3.5" aria-hidden="true" />{{ plan ? plan.name : 'Plans' }}
          </RouterLink>
          <h1 class="text-2xl font-semibold tracking-tight">{{ plan ? plan.name : 'New plan' }}</h1>
          <div class="mt-1.5 flex flex-wrap items-center gap-2.5 text-[13px] text-muted-foreground">
            <span class="inline-flex items-center gap-2 text-foreground">
              <StatusDot :tone="published ? 'success' : 'neutral'" />{{ published ? 'Published' : 'Draft' }}
            </span>
            <template v-if="plan && published">
              <StatusCapsule :on="plan.isActive">{{ plan.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
              <span v-if="plan.currentVersion.publishedAt">Published {{ formatDate(plan.currentVersion.publishedAt) }}</span>
              <span class="tabular-nums">{{ plan.currentSubscriptionCount }} {{ plan.currentSubscriptionCount === 1 ? 'subscription' : 'subscriptions' }}</span>
            </template>
            <span v-if="!plan">Not saved yet. Fill in every step, then save it as a draft or publish it.</span>
          </div>
        </div>

        <div class="flex flex-wrap items-center gap-2.5">
          <span v-if="plan && isDraft && savedText" class="inline-flex items-center gap-1.5 text-[13px] text-muted-foreground" data-test="saved">
            <Check class="size-3.5" aria-hidden="true" />{{ savedText }}
          </span>
          <Button v-if="canDelete" variant="outline" :disabled="saving" data-test="delete-plan" @click="deleteError = null; deleteOpen = true">Delete draft</Button>
          <span v-if="dirty" class="inline-flex items-center gap-1.5 text-[13px] text-muted-foreground" data-test="unsaved">
            <StatusDot tone="warning" />Unsaved changes
          </span>
          <template v-if="plan && published && canPublish">
            <Button v-if="plan.isActive" variant="outline" :disabled="saving" data-test="plan-switch-off" @click="switchOffOpen = true">Switch off</Button>
            <Button v-else variant="outline" :disabled="saving" data-test="plan-switch-on" @click="turnOn">Switch on</Button>
          </template>
          <Button v-if="canSave" :disabled="saving || !dirty" data-test="save-changes" @click="savePlan()">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            Save changes
          </Button>
        </div>
      </div>

      <AppAlert v-if="pageError" variant="danger" :title="pageError" />

      <div v-if="scheduledAt && isDraft" class="flex flex-wrap items-center gap-3 rounded-xl border px-4 py-3 text-sm leading-normal" data-test="scheduled">
        <Clock class="size-4.5 shrink-0" aria-hidden="true" />
        <span class="min-w-60 flex-1">
          <span class="font-semibold">Publishes on {{ formatDateTime(scheduledAt) }}</span><template v-if="check?.publishScheduledByName">, set by {{ check.publishScheduledByName }}</template>.
          It’s checked again then: if anything is missing it stays a draft. You can keep editing until then.
        </span>
        <Button v-if="canPublish" variant="outline" size="sm" :disabled="saving" data-test="cancel-schedule" @click="cancelSchedule">Cancel schedule</Button>
      </div>
      <AppAlert v-if="check?.publishFailedReason && isDraft" variant="attention" :title="`The scheduled publish didn't happen: ${check.publishFailedReason}`" />

      <Card as="section" aria-label="Plan steps" class="gap-0 overflow-clip p-0">
        <nav aria-label="Steps">
          <ol class="m-0 flex list-none border-b p-0">
            <li v-for="(item, index) in steps" :key="item.key" class="min-w-0 flex-1">
              <button
                type="button"
                :aria-current="item.key === step ? 'step' : undefined"
                :disabled="saving"
                :class="[
                  'group -mb-px flex w-full flex-col items-center gap-1.5 border-b-2 px-1 py-3 text-center md:flex-row md:items-start md:gap-3 md:px-5 md:py-4 md:text-left',
                  item.key === step ? 'border-foreground' : 'border-transparent',
                ]"
                :data-test="`step-${item.key}`"
                @click="goTo(item.key)"
              >
                <span
                  :class="[
                    'inline-flex size-6.5 shrink-0 items-center justify-center rounded-full text-[13px] font-semibold tabular-nums',
                    stepState(item.key) === 'current' && 'bg-primary text-primary-foreground',
                    stepState(item.key) === 'error' && 'bg-danger text-white',
                    stepState(item.key) === 'done' && 'text-foreground ring-[1.5px] ring-foreground ring-inset',
                    stepState(item.key) === 'todo' && 'text-muted-foreground ring-[1.5px] ring-border ring-inset',
                  ]"
                >
                  <Check v-if="stepState(item.key) === 'done'" class="size-3.5" aria-label="Done" />
                  <template v-else-if="stepState(item.key) === 'error'">!</template>
                  <template v-else>{{ index + 1 }}</template>
                </span>
                <span class="flex min-w-0 flex-col gap-0.5">
                  <span class="text-xs font-semibold group-hover:underline md:text-sm">{{ item.label }}</span>
                  <span :class="['hidden truncate text-xs md:block', stepState(item.key) === 'error' ? 'text-danger' : 'text-muted-foreground']">
                    {{ stepState(item.key) === 'error' ? 'Needs attention' : stepSummary(item.key, form) }}
                  </span>
                </span>
              </button>
            </li>
          </ol>
        </nav>

        <div class="flex flex-col gap-5 p-5 md:p-6">
          <span class="text-[13px] text-muted-foreground md:hidden">Step {{ stepIndex + 1 }} of {{ steps.length }}, {{ steps[stepIndex]!.label }}</span>

          <div v-if="step === 'prices' && problemsShown" role="alert" class="flex flex-col gap-2.5 rounded-xl border border-danger px-4 py-3.5" data-test="publish-check">
            <h3 class="m-0 text-[15px] font-semibold">Can’t publish yet</h3>
            <ul class="m-0 flex list-none flex-col gap-2 p-0">
              <li v-for="problem in check!.problems" :key="problem.message" class="flex flex-wrap items-center gap-2.5 text-sm leading-normal">
                <StatusDot tone="danger" />
                <span class="min-w-50 flex-1">{{ problem.message }}</span>
                <Button v-if="stepFromCheck[problem.step]" variant="outline" size="sm" @click="goTo(stepFromCheck[problem.step]!)">Go to {{ problem.step }}</Button>
              </li>
            </ul>
            <div v-if="check!.warnings.length" class="flex flex-col gap-1.5 border-t pt-2.5">
              <span class="text-[13px] font-medium">These don’t stop publishing</span>
              <span v-for="warning in check!.warnings" :key="warning.message" class="flex items-center gap-2.5 text-sm">
                <StatusDot tone="warning" />{{ warning.message }}
              </span>
            </div>
          </div>

          <AppAlert v-if="stepAlerts[step]" variant="danger" :title="stepAlerts[step]!" />

          <PlanBasicsStep
            v-if="step === 'basics'"
            v-model:form="form"
            v-model:name-status="nameStatus"
            v-model:code-status="codeStatus"
            :errors="errors.basics ?? {}"
            :plan-id="plan?.id"
            :code-locked="!!plan?.hasSubscriptions"
            :readonly="readonly"
          />
          <PlanBillingStep
            v-else-if="step === 'billing'"
            v-model:form="form"
            :errors="errors.billing ?? {}"
            :interval-locked="!!plan?.hasSubscriptions"
            :model-locked="published"
            :published="published"
            :readonly="readonly"
          />
          <PlanApplicationsStep
            v-else-if="step === 'applications'"
            v-model:form="form"
            :errors="errors.applications ?? {}"
            :locked="published"
            :readonly="readonly"
          />
          <PlanPricesStep
            v-else
            v-model:form="form"
            :errors="errors.prices ?? {}"
            :regions="regions"
            :published="published"
            :readonly="readonly"
            :can-switch="canSave && !dirty"
            @switch-off="price => priceOff = price"
            @switch-on="priceOn"
          />
        </div>

        <div class="flex flex-wrap items-center gap-2.5 border-t px-5 py-4 md:px-6">
          <Button v-if="previous" variant="outline" class="flex-auto md:flex-none" :disabled="saving" data-test="back" @click="goTo(previous.key)">Back</Button>
          <span class="hidden flex-1 md:block" />
          <Button v-if="next" class="flex-auto md:flex-none" :disabled="saving" data-test="next" @click="goTo(next.key)">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            Next: {{ next.label }}
          </Button>
          <template v-else-if="isDraft && canPublish">
            <Button variant="outline" class="flex-auto md:flex-none" :disabled="saving" data-test="schedule" @click="openSchedule">Schedule</Button>
            <Button class="flex-auto md:flex-none" :disabled="saving" data-test="publish" @click="publish">
              <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
              Publish
            </Button>
          </template>
        </div>
      </Card>

      <SchedulePublishDialog
        :open="scheduleOpen"
        :plan-name="form.name || 'the plan'"
        :saving="saving"
        :error="scheduleError"
        @schedule="schedule"
        @cancel="scheduleOpen = false; moveToSavedPlan()"
      />
      <SwitchPlanOffDialog
        v-if="plan"
        :open="switchOffOpen"
        :plan-id="plan.id"
        :plan-name="plan.name"
        :row-version="plan.rowVersion"
        @done="switchOffOpen = false; reload()"
        @cancel="switchOffOpen = false"
      />
      <PriceSwitchOffDialog
        v-if="plan"
        :open="!!priceOff"
        :plan-id="plan.id"
        :price-id="priceOff?.priceId ?? null"
        :label="priceLabel(priceOff)"
        :row-version="plan.rowVersion"
        @done="priceOff = null; reload()"
        @cancel="priceOff = null"
      />
      <ConfirmDialog
        v-if="plan"
        :open="deleteOpen"
        :title="`Delete ${plan.name}?`"
        description="The draft, its applications and its prices are removed for good, and its name and code can be used again. No organization has used it."
        confirm-text="Delete draft"
        danger
        :loading="saving"
        :error="deleteError"
        @confirm="removeDraft"
        @cancel="deleteOpen = false"
      />
    </template>
  </div>
</template>
