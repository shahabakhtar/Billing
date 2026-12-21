<script setup lang="ts">
import type { PlanOption } from '@/services/organizations'
import type { FormErrors, OrganizationForm } from '../../organizationForm'
import { Minus, Plus } from '@lucide/vue'
import { computed } from 'vue'
import FieldError from '@/components/form/FieldError.vue'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { formatMoney } from '@/lib/format/money'
import { extraFieldId, extraFeatures, extraQuantity, extrasAmount, includedText, packText, unitLabel } from '../../organizationForm'

/** How many extra units to buy of each feature the plan sells extras for: typed, or with − and +. */
const props = defineProps<{ plan: PlanOption, errors: FormErrors, error?: string }>()
const form = defineModel<OrganizationForm>('form', { required: true })
const emit = defineEmits<{ changePlan: [] }>()

const items = computed(() => extraFeatures(props.plan))
const quantity = (id: string) => extraQuantity(form.value.extras, id)
const stepOf = (item: { feature: { additionalQuantityStep: number } }) => Math.max(1, item.feature.additionalQuantityStep)

function setText(id: string, value: string | number) {
  form.value.extras = { ...form.value.extras, [id]: String(value) }
}

// − and + move to the previous or next whole pack, within 0 and the maximum.
function change(id: string, by: number, step: number, max: number) {
  const current = quantity(id)
  const next = by > 0 ? Math.floor(current / step) * step + step : Math.ceil(current / step) * step - step
  setText(id, Math.min(max, Math.max(0, next)))
}
</script>

<template>
  <div class="flex flex-col gap-5">
    <div class="flex flex-wrap items-center gap-3 rounded-xl bg-muted px-4 py-3">
      <span class="flex min-w-0 flex-1 flex-col">
        <span class="text-sm font-medium">{{ plan.name }}</span>
        <span class="text-[13px] text-muted-foreground">
          {{ plan.amount ? formatMoney(plan.amount, plan.currency) : 'Free' }} {{ plan.interval === 'Monthly' ? 'a month' : 'a year' }}
          · {{ plan.trialDays ? `${plan.trialDays}-day trial` : 'No trial' }}
        </span>
      </span>
      <Button type="button" variant="outline" size="sm" data-test="change-plan" @click="emit('changePlan')">Change plan</Button>
    </div>

    <p class="m-0 text-[13px] text-muted-foreground">
      Extras are added to the first invoice and can be used once it’s paid. Until then the organization gets what the plan includes.
    </p>
    <p v-if="error" id="org-extras" aria-invalid="true" tabindex="-1" role="alert" class="m-0 text-[13px] text-danger">{{ error }}</p>

    <p v-if="!items.length" class="m-0 rounded-xl border px-4 py-6 text-center text-sm text-muted-foreground" data-test="no-extras">
      {{ plan.name }} sells no extras. Select Next to review.
    </p>

    <ul v-else class="m-0 flex list-none flex-col divide-y rounded-xl border p-0">
      <li v-for="item in items" :key="item.feature.applicationFeatureId" class="flex flex-col gap-2 px-4 py-3.5">
        <div class="flex flex-wrap items-center gap-4">
          <span class="flex min-w-48 flex-1 flex-col gap-0.5">
            <label :for="extraFieldId(item.feature.applicationFeatureId)" class="text-sm font-medium">{{ item.application }} {{ unitLabel(item.feature) }}</label>
            <span :id="`${extraFieldId(item.feature.applicationFeatureId)}-hint`" class="text-[13px] text-muted-foreground">
              {{ includedText(item.feature) }} in the plan · {{ formatMoney(item.feature.extraPackAmount!, plan.currency) }} {{ packText(item.feature) }}
              · up to {{ item.feature.maxAdditionalQuantity }} more<template v-if="stepOf(item) > 1">, in packs of {{ stepOf(item) }}</template>
            </span>
          </span>
          <div class="flex items-center gap-2">
            <Button
              type="button"
              variant="outline"
              size="icon-sm"
              :aria-label="`Fewer ${unitLabel(item.feature)}`"
              :disabled="!quantity(item.feature.applicationFeatureId)"
              :data-test="`less-${item.feature.code}`"
              @click="change(item.feature.applicationFeatureId, -1, stepOf(item), item.feature.maxAdditionalQuantity)"
            >
              <Minus />
            </Button>
            <Input
              :id="extraFieldId(item.feature.applicationFeatureId)"
              :model-value="form.extras[item.feature.applicationFeatureId] ?? ''"
              class="w-20 text-center tabular-nums"
              inputmode="numeric"
              placeholder="0"
              autocomplete="off"
              :aria-invalid="errors[extraFieldId(item.feature.applicationFeatureId)] ? 'true' : undefined"
              :aria-describedby="errors[extraFieldId(item.feature.applicationFeatureId)] ? `${extraFieldId(item.feature.applicationFeatureId)}-error` : `${extraFieldId(item.feature.applicationFeatureId)}-hint`"
              :data-test="`extra-${item.feature.code}`"
              @update:model-value="value => setText(item.feature.applicationFeatureId, String(value))"
            />
            <Button
              type="button"
              variant="outline"
              size="icon-sm"
              :aria-label="`More ${unitLabel(item.feature)}`"
              :disabled="quantity(item.feature.applicationFeatureId) + stepOf(item) > item.feature.maxAdditionalQuantity"
              :data-test="`more-${item.feature.code}`"
              @click="change(item.feature.applicationFeatureId, 1, stepOf(item), item.feature.maxAdditionalQuantity)"
            >
              <Plus />
            </Button>
            <span class="w-28 text-right text-sm tabular-nums">
              {{ quantity(item.feature.applicationFeatureId) ? formatMoney(extrasAmount(quantity(item.feature.applicationFeatureId), item.feature), plan.currency) : '—' }}
            </span>
          </div>
        </div>
        <FieldError v-if="errors[extraFieldId(item.feature.applicationFeatureId)]" :id="`${extraFieldId(item.feature.applicationFeatureId)}-error`" class="md:text-right">
          {{ errors[extraFieldId(item.feature.applicationFeatureId)] }}
        </FieldError>
      </li>
    </ul>
  </div>
</template>
