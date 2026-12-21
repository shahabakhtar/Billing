<script setup lang="ts">
import type { OwnerEmailCheck, PlanOption } from '@/services/organizations'
import type { OrganizationForm, StepKey } from '../../organizationForm'
import { computed } from 'vue'
import { Button } from '@/components/ui/button'
import { formatMoney } from '@/lib/format/money'
import { estimateFirstInvoice, extraFeatures, extraQuantity, extrasAmount, includedText, unitLabel } from '../../organizationForm'
import { companySizeOptions, formatDay, industryOptions, labelOf, monogram, referralOptions } from '../../organizationOptions'

const props = defineProps<{ form: OrganizationForm, plan: PlanOption, countryName: string, ownerCheck: OwnerEmailCheck | null }>()
const emit = defineEmits<{ edit: [step: StepKey] }>()

const invoice = computed(() => estimateFirstInvoice(props.plan, props.form.extras))
const money = (amount: number) => formatMoney(amount, props.plan.currency)
const existingOwner = computed(() => props.ownerCheck?.status === 'OrganizationUser' ? props.ownerCheck : null)
const ownerName = computed(() => existingOwner.value
  ? `${existingOwner.value.firstName ?? ''} ${existingOwner.value.lastName ?? ''}`.trim()
  : `${props.form.owner.firstName} ${props.form.owner.lastName}`.trim())
const address = computed(() => [props.form.address.line1, props.form.address.line2, props.form.address.city, props.form.address.state, props.form.address.postalCode]
  .map(part => part.trim()).filter(Boolean).join(', '))

const extras = computed(() => extraFeatures(props.plan)
  .map(item => ({ ...item, quantity: extraQuantity(props.form.extras, item.feature.applicationFeatureId) }))
  .filter(item => item.quantity > 0))
const sellsExtras = computed(() => extraFeatures(props.plan).length > 0)

const startText = computed(() => {
  if (invoice.value.status === 'Active') return 'Active today, nothing to pay'
  if (invoice.value.status === 'Trialing') return 'Trialing today'
  return 'Pending until the first invoice is paid'
})
const trialText = computed(() => invoice.value.trialLastDay
  ? `${props.plan.trialDays} days, until ${formatDay(invoice.value.trialLastDay)}`
  : props.plan.trialDays && invoice.value.paidOnCreate ? 'None: nothing to pay, so it starts at once' : 'None')

const sections = computed(() => [
  {
    step: 'organization' as StepKey,
    title: 'Organization',
    values: [
      { label: 'Name', value: props.form.name },
      { label: 'Legal name', value: props.form.legalName },
      { label: 'Registration number', value: props.form.registrationNumber },
      { label: 'Country', value: props.countryName },
      { label: 'Email', value: props.form.email },
      { label: 'Phone', value: props.form.phoneNumber },
      { label: 'Website', value: props.form.website },
      { label: 'Address', value: address.value },
    ],
  },
  {
    step: 'about' as StepKey,
    title: 'About',
    values: [
      { label: 'Company size', value: labelOf(companySizeOptions, props.form.companySize) },
      { label: 'Industry', value: labelOf(industryOptions, props.form.industry) },
      { label: 'Heard about us', value: labelOf(referralOptions, props.form.referralSource) },
    ],
  },
  {
    step: 'owner' as StepKey,
    title: 'Owner',
    values: [
      { label: 'Name', value: ownerName.value },
      { label: 'Email', value: props.form.owner.email },
      { label: 'Account', value: existingOwner.value ? 'Existing user, added as owner' : 'New user' },
    ],
  },
])

const planFacts = computed(() => [
  { label: 'Plan', value: props.plan.name },
  { label: 'Billing', value: `${props.plan.interval === 'Monthly' ? 'Monthly' : 'Yearly'}, paid by Cash` },
  { label: 'Price', value: props.plan.amount ? `${money(props.plan.amount)} ${props.plan.interval === 'Monthly' ? 'a month' : 'a year'}` : 'Free' },
  { label: 'Users billed', value: props.plan.seatBillingModel === 'PerSeat' ? 'Per seat' : 'As a bundle' },
  { label: 'Trial', value: trialText.value },
  { label: 'Starts', value: startText.value },
])
</script>

<template>
  <article class="overflow-clip rounded-xl border" aria-label="Summary" data-test="review">
    <header class="flex flex-wrap items-center gap-4 border-b bg-muted px-5 py-4">
      <span class="inline-flex size-11 shrink-0 items-center justify-center rounded-xl bg-foreground text-sm font-semibold text-background" aria-hidden="true">{{ monogram(form.name) }}</span>
      <span class="flex min-w-0 flex-1 flex-col gap-1.5">
        <span class="truncate text-base font-semibold">{{ form.name }}</span>
        <span class="flex flex-wrap gap-1.5">
          <span v-for="chip in [countryName, plan.currency, labelOf(companySizeOptions, form.companySize), labelOf(industryOptions, form.industry)].filter(Boolean)" :key="chip" class="inline-flex h-6 items-center rounded-full border bg-card px-2.5 text-xs">{{ chip }}</span>
        </span>
      </span>
      <span class="flex flex-col items-end">
        <span class="text-xs text-muted-foreground">First invoice</span>
        <span class="text-lg font-semibold tabular-nums" data-test="review-total">{{ money(invoice.total) }}</span>
        <span class="text-xs text-muted-foreground">{{ invoice.paidOnCreate ? 'Paid when created' : `Due ${formatDay(invoice.dueOn)}` }}</span>
      </span>
    </header>

    <section v-for="section in sections" :key="section.step" class="grid gap-3 border-b px-5 py-4 md:grid-cols-[160px_1fr_auto] md:gap-6">
      <h3 class="m-0 text-sm font-semibold">{{ section.title }}</h3>
      <dl class="m-0 grid gap-x-6 gap-y-2.5 sm:grid-cols-2">
        <div v-for="item in section.values.filter(value => value.value)" :key="item.label" class="flex min-w-0 flex-col">
          <dt class="text-xs text-muted-foreground">{{ item.label }}</dt>
          <dd class="m-0 text-sm break-words">{{ item.value }}</dd>
        </div>
      </dl>
      <Button variant="outline" size="sm" class="justify-self-start" :data-test="`edit-${section.step}`" @click="emit('edit', section.step)">Edit</Button>
    </section>

    <section class="grid gap-3 px-5 py-4 md:grid-cols-[160px_1fr_auto] md:gap-6">
      <h3 class="m-0 text-sm font-semibold">Plan and extras</h3>
      <div class="flex min-w-0 flex-col gap-5">
        <dl class="m-0 grid gap-x-6 gap-y-2.5 sm:grid-cols-2 xl:grid-cols-3" data-test="review-plan">
          <div v-for="item in planFacts" :key="item.label" class="flex min-w-0 flex-col">
            <dt class="text-xs text-muted-foreground">{{ item.label }}</dt>
            <dd class="m-0 text-sm">{{ item.value }}</dd>
          </div>
        </dl>

        <div class="flex flex-col gap-2" data-test="review-extras">
          <h4 class="m-0 text-xs font-semibold tracking-wide text-muted-foreground uppercase">Extras bought</h4>
          <ul v-if="extras.length" class="m-0 flex list-none flex-col gap-1.5 p-0">
            <li v-for="item in extras" :key="item.feature.applicationFeatureId" class="flex flex-wrap items-baseline gap-x-2 text-sm">
              <span class="font-medium">{{ item.application }} {{ unitLabel(item.feature) }}: +{{ item.quantity }}</span>
              <span class="text-muted-foreground">({{ includedText(item.feature) }} in the plan, {{ (item.feature.quantity ?? 0) + item.quantity }} in all)</span>
              <span class="ml-auto tabular-nums">{{ money(extrasAmount(item.quantity, item.feature)) }}</span>
            </li>
          </ul>
          <p v-else class="m-0 text-sm text-muted-foreground">
            {{ sellsExtras ? 'None. They get what the plan includes.' : `${plan.name} sells no extras.` }}
          </p>
          <p v-if="extras.length" class="m-0 text-[13px] text-muted-foreground">Usable once the first invoice is paid. Until then they get what the plan includes.</p>
        </div>

        <div class="flex flex-col gap-2" data-test="review-invoice">
          <h4 class="m-0 text-xs font-semibold tracking-wide text-muted-foreground uppercase">First invoice</h4>
          <ul class="m-0 flex list-none flex-col gap-1.5 p-0">
            <li v-for="line in invoice.lines" :key="line.description" class="flex items-baseline gap-2 text-sm">
              <span class="flex-1">{{ line.description }}<template v-if="line.quantity > 1"> × {{ line.quantity }}</template></span>
              <span class="tabular-nums">{{ money(line.total) }}</span>
            </li>
            <li class="flex items-baseline gap-2 border-t pt-2 text-sm font-semibold">
              <span class="flex-1">Total</span>
              <span class="tabular-nums">{{ money(invoice.total) }}</span>
            </li>
          </ul>
          <p class="m-0 text-[13px] text-muted-foreground">
            <template v-if="invoice.paidOnCreate">Nothing to pay: it’s marked paid when the organization is created.</template>
            <template v-else>Due {{ formatDay(invoice.dueOn) }}, payable until {{ formatDay(invoice.payableUntil) }}. The owner gets it by email with the welcome message.</template>
          </p>
        </div>
      </div>
      <div class="flex flex-row gap-2 justify-self-start md:flex-col">
        <Button variant="outline" size="sm" data-test="edit-plan" @click="emit('edit', 'plan')">Edit plan</Button>
        <Button variant="outline" size="sm" data-test="edit-extras" @click="emit('edit', 'extras')">Edit extras</Button>
      </div>
    </section>
  </article>
</template>
