<script setup lang="ts">
import type { EmailCheckStatus } from '@/components/form/EmailInput.vue'
import type { OwnerEmailCheck, PlanOption } from '@/services/organizations'
import type { CountryOption } from '@/services/regions'
import type { FormErrors, StepKey } from '../organizationForm'
import { Check, ChevronLeft, LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { onBeforeRouteLeave, RouterLink, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError, isFieldError } from '@/api/errors'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { focusFirstError, pageError as pageMessage } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { createOrganization } from '@/services/organizations'
import { lookupAllCountries } from '@/services/regions'
import OrganizationAboutStep from '../components/steps/OrganizationAboutStep.vue'
import OrganizationDetailsStep from '../components/steps/OrganizationDetailsStep.vue'
import OrganizationExtrasStep from '../components/steps/OrganizationExtrasStep.vue'
import OrganizationOwnerStep from '../components/steps/OrganizationOwnerStep.vue'
import OrganizationPlanStep from '../components/steps/OrganizationPlanStep.vue'
import OrganizationReviewStep from '../components/steps/OrganizationReviewStep.vue'
import { emptyForm, estimateFirstInvoice, fieldFromErrorKey, steps, stepSummary, toRequest, validateStep } from '../organizationForm'
import { formatDay } from '../organizationOptions'

/**
 * Creates an organization in six steps: its details, about it, its owner, its plan, extras, then a review.
 * Nothing is saved until Create on the review: the server creates the organization, owner, subscription and first
 * invoice together and emails the owner.
 */
const router = useRouter()

const form = ref(emptyForm())
const step = ref<StepKey>('organization')
const furthest = ref(0)
const errors = ref<Partial<Record<StepKey, FormErrors>>>({})
const pageError = ref<string | null>(null)
const saving = ref(false)
const created = ref(false)

const ownerCheck = ref<OwnerEmailCheck | null>(null)
const emailStatus = ref<EmailCheckStatus>('idle')

const countries = ref<CountryOption[]>([])
const countriesError = ref<string | null>(null)
lookupAllCountries()
  .then(page => countries.value = page.items)
  .catch(() => countriesError.value = 'Couldn\'t load the countries. Refresh the page to try again.')
const countryName = computed(() => countries.value.find(country => country.code === form.value.countryCode)?.name ?? form.value.countryCode)

// The chosen plan as the plan step listed it, so the later steps don't depend on which page it was on.
const plan = ref<PlanOption | null>(null)

// Another country can mean another region, so other plans and prices.
watch(() => form.value.countryCode, () => {
  plan.value = null
  form.value.planId = ''
  form.value.extras = {}
})

const stepIndex = computed(() => steps.findIndex(item => item.key === step.value))
const next = computed(() => steps[stepIndex.value + 1])
const previous = computed(() => steps[stepIndex.value - 1])

async function validate(key: StepKey, focus = true) {
  const found = validateStep(key, form.value, ownerCheck.value, plan.value)
  if (key === 'owner' && emailStatus.value === 'taken') found['owner-email'] = 'This email belongs to an admin of this portal. Use another email for the owner.'
  errors.value = { ...errors.value, [key]: { ...serverErrors(key), ...found } }
  if (!Object.keys(errors.value[key]!).length) return true
  if (focus) {
    step.value = key
    await focusFirstError()
  }
  return false
}

// Errors the server gave stay on their field until the admin changes that step.
const serverFieldErrors = ref<Partial<Record<StepKey, FormErrors>>>({})
const serverErrors = (key: StepKey) => serverFieldErrors.value[key] ?? {}

async function goTo(target: StepKey) {
  if (saving.value || target === step.value) return
  const targetIndex = steps.findIndex(item => item.key === target)
  if (targetIndex > stepIndex.value) {
    for (const item of steps.slice(0, targetIndex)) {
      if (item.key === 'review') break
      if (!await validate(item.key)) return
      if (item.key === 'owner' && emailStatus.value === 'checking') return
    }
  }
  furthest.value = Math.max(furthest.value, targetIndex)
  step.value = target
}

function choosePlan(chosen: PlanOption) {
  if (form.value.planId !== chosen.id) form.value.extras = {}
  plan.value = chosen
  form.value.planId = chosen.id
  errors.value = { ...errors.value, plan: {} }
  serverFieldErrors.value = { ...serverFieldErrors.value, plan: {}, extras: {} }
  void goTo('extras')
}

function stepState(key: StepKey) {
  if (key === step.value) return 'current'
  if (Object.keys(errors.value[key] ?? {}).length) return 'error'
  const index = steps.findIndex(item => item.key === key)
  if (index <= furthest.value && index < steps.length - 1 && !Object.keys(validateStep(key, form.value, ownerCheck.value, plan.value)).length) return 'done'
  return 'todo'
}

// Once a step shows errors, they clear as the admin fixes them.
watch(form, (value) => {
  for (const key of Object.keys(errors.value) as StepKey[]) {
    if (Object.keys(errors.value[key] ?? {}).length) {
      serverFieldErrors.value = { ...serverFieldErrors.value, [key]: {} }
      errors.value = { ...errors.value, [key]: validateStep(key, value, ownerCheck.value, plan.value) }
    }
  }
}, { deep: true })

// Extras are checked as they are typed, like an email's format.
watch(() => form.value.extras, (extras) => {
  errors.value = { ...errors.value, extras: validateStep('extras', { ...form.value, extras }, ownerCheck.value, plan.value) }
}, { deep: true })

function showServerError(failure: unknown) {
  if (!(failure instanceof ApiError)) {
    pageError.value = 'Something went wrong. Please try again.'
    return
  }
  let first: StepKey | null = null
  const fields: Partial<Record<StepKey, FormErrors>> = {}
  for (const item of failure.errors) {
    if (!isFieldError(item) || !item.message) continue
    const key = String(item.key).split('.').map(part => part.charAt(0).toLowerCase() + part.slice(1)).join('.').replace(/\[\d+\].*$/, '')
    const target = fieldFromErrorKey[key]
    if (!target) continue
    fields[target.step] = { ...fields[target.step], [target.field]: item.message }
    if (!first || steps.findIndex(entry => entry.key === target.step) < steps.findIndex(entry => entry.key === first)) first = target.step
  }
  if (!first) {
    pageError.value = pageMessage(failure)
    return
  }
  serverFieldErrors.value = fields
  errors.value = { ...errors.value, ...fields }
  step.value = first
  void focusFirstError()
}

async function create() {
  for (const item of steps) {
    if (item.key !== 'review' && !await validate(item.key)) return
  }
  if (!plan.value) {
    step.value = 'plan'
    return
  }
  saving.value = true
  pageError.value = null
  try {
    const result = await createOrganization(toRequest(form.value, plan.value, ownerCheck.value))
    created.value = true
    toast.success(result.invoiceTotal
      ? `${form.value.name.trim()} created. Invoice ${result.invoiceNumber} for ${formatMoney(result.invoiceTotal, result.currency)} is due ${formatDay(result.dueOn)}.`
      : `${form.value.name.trim()} created on ${plan.value.name}.`)
    await router.replace({ name: 'organization', params: { id: result.id } })
  }
  catch (failure) {
    showServerError(failure)
  }
  finally {
    saving.value = false
  }
}

const createLabel = computed(() => {
  if (!plan.value) return 'Create organization'
  const estimate = estimateFirstInvoice(plan.value, form.value.extras)
  return estimate.paidOnCreate ? 'Create organization' : `Create and issue ${formatMoney(estimate.total, plan.value.currency)} invoice`
})

const dirty = computed(() => JSON.stringify(form.value) !== JSON.stringify(emptyForm()))
onBeforeRouteLeave(() => {
  if (created.value || !dirty.value) return true
  return window.confirm('The organization isn\'t created yet. Leave and lose what you entered?')
})
</script>

<template>
  <div class="flex flex-col gap-5">
    <div>
      <RouterLink :to="{ name: 'organizations' }" class="mb-2 inline-flex items-center gap-1.5 text-[13px] text-muted-foreground hover:text-foreground">
        <ChevronLeft class="size-3.5" aria-hidden="true" />Organizations
      </RouterLink>
      <h1 class="text-2xl font-semibold tracking-tight">Create organization</h1>
      <p class="mt-1.5 text-[13px] text-muted-foreground">
        Nothing is saved until you select Create on the last step. Then the owner gets a welcome email with the first invoice.
      </p>
    </div>

    <AppAlert v-if="pageError" variant="danger" :title="pageError" />

    <Card as="section" aria-label="Organization steps" class="gap-0 overflow-clip p-0">
      <nav aria-label="Steps">
        <ol class="m-0 flex list-none border-b p-0">
          <li v-for="(item, index) in steps" :key="item.key" class="min-w-0 flex-1">
            <button
              type="button"
              :aria-current="item.key === step ? 'step' : undefined"
              :disabled="saving"
              :class="[
                'group -mb-px flex w-full flex-col items-center gap-1.5 border-b-2 px-1 py-3 text-center xl:flex-row xl:items-start xl:gap-3 xl:px-4 xl:py-4 xl:text-left',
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
                <span class="text-xs font-semibold group-hover:underline xl:text-sm">{{ item.label }}</span>
                <span :class="['hidden truncate text-xs xl:block', stepState(item.key) === 'error' ? 'text-danger' : 'text-muted-foreground']">
                  {{ stepState(item.key) === 'error' ? 'Needs attention' : stepSummary(item.key, form, plan, countryName) }}
                </span>
              </span>
            </button>
          </li>
        </ol>
      </nav>

      <form v-scroll-to-error novalidate class="flex flex-col gap-5 p-5 md:p-6" @submit.prevent>
        <span class="text-[13px] text-muted-foreground xl:hidden">Step {{ stepIndex + 1 }} of {{ steps.length }}, {{ steps[stepIndex]!.label }}</span>

        <OrganizationDetailsStep v-if="step === 'organization'" v-model:form="form" :errors="errors.organization ?? {}" :countries="countries" :countries-error="countriesError" />
        <OrganizationAboutStep v-else-if="step === 'about'" v-model:form="form" :errors="errors.about ?? {}" />
        <OrganizationOwnerStep v-else-if="step === 'owner'" v-model:form="form" v-model:owner-check="ownerCheck" v-model:email-status="emailStatus" :errors="errors.owner ?? {}" />
        <OrganizationPlanStep
          v-else-if="step === 'plan'"
          v-model:form="form"
          :errors="errors.plan ?? {}"
          @choose="choosePlan"
        />
        <template v-else-if="!plan">
          <AppAlert variant="attention" title="Choose a plan first.">
            <template #action>
              <Button variant="outline" size="sm" @click="step = 'plan'">Go to Plan</Button>
            </template>
          </AppAlert>
        </template>
        <OrganizationExtrasStep v-else-if="step === 'extras'" v-model:form="form" :plan="plan" :errors="errors.extras ?? {}" :error="errors.extras?.['org-extras']" @change-plan="step = 'plan'" />
        <OrganizationReviewStep v-else :form="form" :plan="plan" :country-name="countryName" :owner-check="ownerCheck" @edit="goTo" />
      </form>

      <div class="flex flex-wrap items-center gap-2.5 border-t px-5 py-4 md:px-6">
        <Button v-if="previous" variant="outline" class="flex-auto md:flex-none" :disabled="saving" data-test="back" @click="goTo(previous.key)">Back</Button>
        <span class="hidden flex-1 md:block" />
        <Button v-if="next && step !== 'plan'" class="flex-auto md:flex-none" :disabled="saving || (step === 'owner' && emailStatus === 'checking')" data-test="next" @click="goTo(next.key)">
          Next: {{ next.label }}
        </Button>
        <Button v-else-if="step === 'plan' && plan" class="flex-auto md:flex-none" data-test="next" @click="goTo('extras')">Next: Extras</Button>
        <Button v-else-if="step === 'review'" class="flex-auto md:flex-none" :disabled="saving || !plan" data-test="create" @click="create">
          <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
          {{ createLabel }}
        </Button>
      </div>
    </Card>
  </div>
</template>
