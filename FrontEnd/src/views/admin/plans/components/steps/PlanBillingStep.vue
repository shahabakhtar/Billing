<script setup lang="ts">
import type { FormErrors, PlanForm } from '../../planForm'
import { Lock } from '@lucide/vue'
import FormField from '@/components/form/FormField.vue'
import RadioCard from '@/components/form/RadioCard.vue'
import FormSection from '../FormSection.vue'

defineProps<{ errors: FormErrors, intervalLocked: boolean, modelLocked: boolean, published: boolean, readonly: boolean }>()
const form = defineModel<PlanForm>('form', { required: true })

const trialPresets = [0, 7, 10, 14, 30]
const isPreset = (days: number) => form.value.trialDays.trim() !== '' && Number(form.value.trialDays) === days
</script>

<template>
  <div class="flex flex-col gap-6">
    <FormSection title="Billing interval" description="How often organizations on this plan are billed. Every price you set is for one interval.">
      <fieldset class="m-0 flex flex-wrap gap-2.5 border-0 p-0" :disabled="readonly" aria-label="Billing interval">
        <RadioCard v-model="form.interval" value="Monthly" name="plan-interval" title="Monthly" :disabled="intervalLocked" data-test="interval-Monthly">
          Renews after the start month’s days: 31 or 30, February counted as 30.
        </RadioCard>
        <RadioCard v-model="form.interval" value="Yearly" name="plan-interval" title="Yearly" :disabled="intervalLocked" data-test="interval-Yearly">
          Renews after 365 days, or 366 when the year has 29 February.
        </RadioCard>
      </fieldset>
      <span v-if="intervalLocked" class="-mt-2 flex items-center gap-1.5 text-[13px] text-muted-foreground">
        <Lock class="size-3.5" aria-hidden="true" />Fixed because organizations subscribe to it. For another interval, create a new plan.
      </span>
    </FormSection>

    <FormSection
      title="Free trial"
      :description="`Days an organization can use the plan before its first invoice is due. An organization gets one trial ever.${published ? ' A change applies to new subscriptions only.' : ''}`"
    >
      <FormField id="plan-trial" label="Trial length" :error="errors['plan-trial']" hint="0 means no trial; at most 365 days." v-slot="field">
        <div class="flex flex-wrap items-center gap-2.5">
          <span
            :class="[
              'inline-flex h-9 w-32 items-center overflow-clip rounded-lg border bg-card focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/20',
              errors['plan-trial'] ? 'border-2 border-danger' : 'border-input',
              readonly && 'opacity-60',
            ]"
          >
            <input
              v-bind="field"
              v-model="form.trialDays"
              inputmode="numeric"
              :disabled="readonly"
              class="h-full w-full min-w-0 border-0 bg-transparent px-3 text-sm tabular-nums outline-0"
              data-test="plan-trial"
            >
            <span class="pr-3 text-sm text-muted-foreground">days</span>
          </span>
          <div class="flex flex-wrap gap-1.5" role="group" aria-label="Common trial lengths">
            <button
              v-for="days in trialPresets"
              :key="days"
              type="button"
              :disabled="readonly"
              :aria-pressed="isPreset(days)"
              :class="[
                'h-7 rounded-md border px-2 text-[13px] disabled:cursor-not-allowed disabled:opacity-60',
                isPreset(days) ? 'border-foreground font-medium ring-1 ring-foreground ring-inset' : 'border-input hover:border-c2',
              ]"
              :data-test="`trial-${days}`"
              @click="form.trialDays = String(days)"
            >
              {{ days === 0 ? 'No trial' : `${days} days` }}
            </button>
          </div>
        </div>
      </FormField>
    </FormSection>

    <FormSection title="How users are sold" description="Both are billed the same way: the plan price covers the included users, and extra packs cost the extra price you set in Prices.">
      <fieldset class="m-0 flex flex-wrap gap-2.5 border-0 p-0" :disabled="readonly" aria-label="How users are sold">
        <RadioCard v-model="form.seatBillingModel" value="PerSeat" name="plan-seat-model" title="Per seat" :disabled="modelLocked" data-test="seat-PerSeat">
          Priced by the user. The included users are the minimum an organization pays for, usually 1.
        </RadioCard>
        <RadioCard v-model="form.seatBillingModel" value="SeatBundle" name="plan-seat-model" title="Bundle" :disabled="modelLocked" data-test="seat-SeatBundle">
          A package with a set number of users, for example 10. More are added in packs.
        </RadioCard>
      </fieldset>
      <span v-if="modelLocked" class="-mt-2 flex items-center gap-1.5 text-[13px] text-muted-foreground">
        <Lock class="size-3.5" aria-hidden="true" />Fixed once published.
      </span>
    </FormSection>
  </div>
</template>
