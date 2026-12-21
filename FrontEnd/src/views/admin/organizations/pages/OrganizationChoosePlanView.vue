<script setup lang="ts">
import type { OrganizationDetails, PlanOption, UnusedAmountPreview } from '@/services/organizations'
import { ChevronLeft, Expand, LoaderCircle } from '@lucide/vue'
import { watchDebounced } from '@vueuse/core'
import { computed, ref, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import StatusBadge from '@/components/display/StatusBadge.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ServerErrorState from '@/components/feedback/ServerErrorState.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import FormField from '@/components/form/FormField.vue'
import Textarea from '@/components/form/Textarea.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { vScrollToError } from '@/directives/scrollToError'
import { fieldErrors, pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { checkPlanFit, choosePlan, getOrganization, previewUnusedAmount } from '@/services/organizations'
import OrganizationExtrasStep from '../components/steps/OrganizationExtrasStep.vue'
import OrganizationPlanStep from '../components/steps/OrganizationPlanStep.vue'
import { emptyForm, estimateFirstInvoice, extraFeatures, extraQuantity } from '../organizationForm'
import { formatDay, subscriptionStatus } from '../organizationOptions'

/** Restart a cancelled organization, or change plan for one that's running: both cancel any current subscription at once and give a new, Pending one (see "Changing plan" in the roadmap). A Pending subscription must be cancelled first, from its invoice. */
const props = defineProps<{ id: string }>()

const router = useRouter()

const organization = ref<OrganizationDetails | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)

const form = ref(emptyForm())
const plan = ref<PlanOption | null>(null)
const reason = ref('')
const errors = ref<Record<string, string>>({})
const formError = ref<string | null>(null)
const fitErrors = ref<string[]>([])
const fitFailure = ref<string | null>(null)
const saving = ref(false)
const preview = ref<UnusedAmountPreview | null>(null)
const breakdown = ref(false)

async function load() {
  loading.value = true
  loadError.value = null
  try {
    organization.value = await getOrganization(props.id)
    form.value.countryCode = organization.value.countryCode
  }
  catch (failure) {
    loadError.value = pageError(failure, 'Couldn\'t load this organization. Please try again.') ?? 'Couldn\'t load this organization. Please try again.'
  }
  finally {
    loading.value = false
  }
}
void load()

async function loadPreview() {
  try {
    preview.value = await previewUnusedAmount(props.id)
  }
  catch {
    // Advisory only; a failed preview just shows no unused-amount breakdown.
  }
}
void loadPreview()

/** Cancelled, or never had a subscription: an ordinary restart. Trialing, Active or Grace: changing plan. Pending: refused, the invoice must be cancelled first. */
const mode = computed<'restart' | 'change' | 'pending-refused' | null>(() => {
  const subscription = organization.value?.subscription
  if (!organization.value) return null
  if (!subscription || subscription.status === 'Cancelled') return 'restart'
  if (subscription.status === 'Pending') return 'pending-refused'
  return 'change'
})

function choosePlanOption(option: PlanOption) {
  plan.value = option
  form.value.planId = option.id
  form.value.extras = {}
  delete errors.value['org-plan']
}

const estimate = computed(() => plan.value ? estimateFirstInvoice({ ...plan.value, trialDays: 0 }, form.value.extras) : null)
const dueNow = computed(() => {
  if (!estimate.value) return 0
  if (!preview.value?.lines.length) return estimate.value.total
  return Math.max(0, estimate.value.total - preview.value.total)
})

let fitRequestId = 0
function clearFit() {
  fitRequestId++
  fitErrors.value = []
  fitFailure.value = null
}

async function checkFit() {
  if (!plan.value) return
  const current = ++fitRequestId
  const extras = extraFeatures(plan.value)
    .map(item => ({ applicationFeatureId: item.feature.applicationFeatureId, quantity: extraQuantity(form.value.extras, item.feature.applicationFeatureId) }))
    .filter(extra => extra.quantity > 0)
  try {
    const result = await checkPlanFit(props.id, { planId: plan.value.id, extras })
    if (current !== fitRequestId) return
    fitErrors.value = result.errors
    fitFailure.value = null
  }
  catch (failure) {
    if (current !== fitRequestId) return
    fitErrors.value = []
    // Submitting stays possible: the server checks again and refuses if it still can't.
    fitFailure.value = pageError(failure, 'Couldn\'t check whether this plan fits. Please try again.')
  }
}
// Another plan makes the old answer wrong at once; typing extras waits for a pause before asking again.
watch(() => form.value.planId, clearFit)
watchDebounced([() => form.value.planId, () => form.value.extras], checkFit, { deep: true, debounce: 300 })

async function submit() {
  if (saving.value) return
  formError.value = null
  const found: Record<string, string> = {}
  if (!form.value.planId) found['org-plan'] = 'Choose a plan.'
  if (!reason.value.trim()) found.reason = 'Give a reason. It is saved with the change.'
  errors.value = found
  if (Object.keys(found).length || fitErrors.value.length) return

  saving.value = true
  try {
    const extras = extraFeatures(plan.value)
      .map(item => ({ applicationFeatureId: item.feature.applicationFeatureId, quantity: extraQuantity(form.value.extras, item.feature.applicationFeatureId) }))
      .filter(extra => extra.quantity > 0)
    const result = await choosePlan(props.id, { planId: form.value.planId, extras, reason: reason.value.trim() })
    toast.success(`Invoice ${result.invoiceNumber} for ${formatMoney(result.invoiceTotal, result.currency)} is due ${formatDay(result.dueOn)}.`)
    await router.replace({ name: 'organization', params: { id: props.id } })
  }
  catch (failure) {
    errors.value = fieldErrors(failure)
    formError.value = pageError(failure, 'Couldn\'t choose this plan. Please try again.', ['reason'])
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <div class="flex flex-col gap-5">
    <div v-if="loading" class="flex flex-col gap-3">
      <Skeleton class="h-6 w-48" />
      <Skeleton class="h-40 w-full" />
    </div>
    <ServerErrorState v-else-if="loadError" :title="loadError" @retry="load" />
    <template v-else-if="organization">
      <div>
        <RouterLink :to="{ name: 'organization', params: { id } }" class="mb-2 inline-flex items-center gap-1.5 text-[13px] text-muted-foreground hover:text-foreground">
          <ChevronLeft class="size-3.5" aria-hidden="true" />{{ organization.name }}
        </RouterLink>
        <div class="flex flex-wrap items-center gap-2.5">
          <h1 class="m-0 text-2xl font-semibold tracking-tight">Choose a plan</h1>
          <StatusBadge v-if="organization.subscription" :tone="subscriptionStatus(organization.subscription.status).tone">
            {{ subscriptionStatus(organization.subscription.status).label }}
          </StatusBadge>
        </div>
        <p class="mt-1.5 text-[13px] text-muted-foreground">
          {{ mode === 'restart'
            ? (organization.subscription ? `Not paid · Last plan: ${organization.subscription.planName}` : 'This organization has no plan yet.')
            : mode === 'change'
              ? `Now on ${organization.subscription?.planName}.`
              : '' }}
        </p>
      </div>

      <AppAlert v-if="mode === 'pending-refused'" variant="attention" title="This organization already has a subscription waiting to be paid.">
        <template #action>
          <Button variant="outline" size="sm" @click="router.replace({ name: 'organization', params: { id } })">Back to organization</Button>
        </template>
        Cancel its invoice first, from the invoice page, then choose a plan here.
      </AppAlert>

      <template v-else>
        <form v-scroll-to-error novalidate class="grid grid-cols-1 gap-5 lg:grid-cols-[1fr_320px]" @submit.prevent="submit">
          <div class="flex flex-col gap-5">
            <Card as="section" aria-label="New plan" class="gap-4 p-5 md:p-6">
              <h2 class="m-0 text-base font-semibold">New plan</h2>
              <OrganizationPlanStep v-model:form="form" :errors="errors" @choose="choosePlanOption" />
            </Card>

            <Card v-if="plan" as="section" aria-label="Users and extras" class="gap-4 p-5 md:p-6">
              <h2 class="m-0 text-base font-semibold">Users and extras on {{ plan.name }}</h2>
              <OrganizationExtrasStep v-model:form="form" :plan="plan" :errors="errors" @change-plan="plan = null; form.planId = ''" />
            </Card>

            <AppAlert v-if="fitFailure" variant="danger" :title="fitFailure" data-test="fit-failure">
              <template #action>
                <Button type="button" variant="outline" size="sm" data-test="fit-retry" @click="checkFit">
                  Check again
                </Button>
              </template>
            </AppAlert>
            <AppAlert v-else-if="fitErrors.length" variant="danger" title="This plan is too small for this organization" data-test="fit-errors">
              <ul class="m-0 list-disc pl-4">
                <li v-for="error in fitErrors" :key="error">{{ error }}</li>
              </ul>
            </AppAlert>

            <Card as="section" aria-label="Reason" class="gap-4 p-5 md:p-6">
              <FormField id="choose-plan-reason" v-slot="field" label="Reason" :error="errors.reason">
                <Textarea v-model="reason" v-bind="field" maxlength="1000" placeholder="Why is this organization getting a new subscription?" data-test="choose-plan-reason" />
              </FormField>
            </Card>
          </div>

          <aside class="h-fit lg:sticky lg:top-5">
            <Card as="section" aria-label="Summary" class="gap-4 p-5 md:p-6">
              <div class="flex items-center justify-between gap-2">
                <h2 class="m-0 text-base font-semibold">{{ mode === 'restart' ? 'New subscription' : 'Change plan' }}</h2>
                <Button
                  v-if="estimate"
                  type="button"
                  variant="outline"
                  size="icon-sm"
                  aria-label="Show the calculation"
                  data-test="open-calculation"
                  @click="breakdown = true"
                >
                  <Expand />
                </Button>
              </div>

              <template v-if="estimate">
                <ul class="m-0 flex list-none flex-col gap-1.5 p-0 text-[13px]">
                  <li v-for="(line, index) in estimate.lines" :key="index" class="flex justify-between gap-3">
                    <span class="text-muted-foreground">{{ line.quantity > 1 ? `${line.quantity}× ` : '' }}{{ line.description }}</span>
                    <span class="tabular-nums">{{ formatMoney(line.total, plan!.currency) }}</span>
                  </li>
                </ul>
                <div class="flex justify-between border-t pt-3 text-sm font-semibold">
                  <span>Total</span>
                  <span class="tabular-nums">{{ formatMoney(estimate.total, plan!.currency) }}</span>
                </div>

                <template v-if="preview && preview.lines.length">
                  <div class="flex flex-col gap-1.5 border-t pt-3" data-test="unused-amount">
                    <div class="flex items-center justify-between text-[13px] font-semibold">
                      <span>Unused amount</span>
                      <span class="tabular-nums text-muted-foreground">-{{ formatMoney(preview.total, plan!.currency) }}</span>
                    </div>
                    <ul class="m-0 flex list-none flex-col gap-1 p-0 text-[13px] text-muted-foreground">
                      <li v-for="(line, index) in preview.lines" :key="index" class="flex justify-between gap-3">
                        <span>{{ line.description }}, {{ line.invoiceNumber }} ({{ line.remainingDays }}/{{ line.periodDays }} days left)</span>
                        <span class="tabular-nums">-{{ formatMoney(line.credit, plan!.currency) }}</span>
                      </li>
                    </ul>
                  </div>
                  <div class="flex justify-between border-t pt-3 text-sm font-semibold">
                    <span>Due now</span>
                    <span class="tabular-nums">{{ formatMoney(dueNow, plan!.currency) }}</span>
                  </div>
                </template>

                <ul class="m-0 flex list-disc flex-col gap-1.5 pl-4 text-[13px] text-muted-foreground">
                  <li>{{ plan!.name }} starts as Pending. The invoice is due {{ formatDay(estimate.dueOn) }} (7 days). Once paid, the subscription is Active and its month starts on the payment date.</li>
                  <li>No trial — this organization already used its trial.</li>
                  <li v-if="mode === 'change'">The current subscription is cancelled right away.</li>
                  <li>If the invoice is not paid by {{ formatDay(estimate.dueOn) }}, it expires and the subscription is cancelled{{ mode === 'restart' ? ' again' : '' }}.</li>
                </ul>
              </template>
              <p v-else class="m-0 text-[13px] text-muted-foreground">Choose a plan to see the invoice.</p>

              <AppAlert v-if="formError" variant="danger" :title="formError" />

              <div class="flex flex-col gap-2">
                <Button type="submit" :disabled="saving || !plan" data-test="choose-plan-submit">
                  <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
                  {{ saving ? 'Saving…' : 'Assign plan' }}
                </Button>
                <Button type="button" variant="outline" :disabled="saving" @click="router.replace({ name: 'organization', params: { id } })">Cancel</Button>
              </div>
            </Card>
          </aside>
        </form>

        <Dialog :open="breakdown" @update:open="breakdown = $event">
          <DialogContent v-if="breakdown && estimate && plan" class="max-h-[94vh] gap-4 overflow-y-auto sm:max-w-[640px]" data-test="calculation-dialog">
            <DialogHeader class="pr-8">
              <DialogTitle>Invoice calculation</DialogTitle>
              <DialogDescription>{{ plan.name }}</DialogDescription>
            </DialogHeader>

            <div class="flex flex-col gap-1.5">
              <h3 class="m-0 text-sm font-semibold">New invoice</h3>
              <ul class="m-0 flex list-none flex-col gap-1.5 p-0 text-[13px]">
                <li v-for="(line, index) in estimate.lines" :key="index" class="flex justify-between gap-3">
                  <span class="text-muted-foreground">{{ line.quantity > 1 ? `${line.quantity}× ` : '' }}{{ line.description }}</span>
                  <span class="tabular-nums">{{ formatMoney(line.total, plan.currency) }}</span>
                </li>
              </ul>
              <div class="flex justify-between border-t pt-2 text-sm font-semibold">
                <span>Total</span>
                <span class="tabular-nums">{{ formatMoney(estimate.total, plan.currency) }}</span>
              </div>
            </div>

            <div v-if="preview?.lines.length" class="flex flex-col gap-2 border-t pt-3">
              <h3 class="m-0 text-sm font-semibold">Unused amount</h3>
              <ul class="m-0 flex list-none flex-col gap-3 p-0">
                <li v-for="(line, index) in preview.lines" :key="index" class="flex flex-col gap-0.5 text-[13px]">
                  <span class="flex justify-between gap-3">
                    <span class="font-medium">{{ line.description }}</span>
                    <span class="tabular-nums">-{{ formatMoney(line.credit, plan.currency) }}</span>
                  </span>
                  <span class="text-muted-foreground">
                    {{ line.invoiceNumber }} · {{ formatMoney(line.amount, plan.currency) }} paid · {{ line.remainingDays }} of {{ line.periodDays }} days left
                  </span>
                </li>
              </ul>
              <div class="flex justify-between border-t pt-2 text-sm font-semibold">
                <span>Unused amount</span>
                <span class="tabular-nums">-{{ formatMoney(preview.total, plan.currency) }}</span>
              </div>
            </div>

            <div class="flex justify-between border-t pt-3 text-base font-semibold">
              <span>Due now</span>
              <span class="tabular-nums">{{ formatMoney(dueNow, plan.currency) }}</span>
            </div>
          </DialogContent>
        </Dialog>
      </template>
    </template>
  </div>
</template>
