import type { InjectionKey, Ref } from 'vue'
import type { OrganizationDetails } from '@/services/organizations'
import { inject } from 'vue'

export interface OrganizationDetailContext {
  organization: Ref<OrganizationDetails | null>
  reload: () => Promise<void>
  openInvoice: (invoiceId: string) => void
}

export const organizationDetailKey: InjectionKey<OrganizationDetailContext> = Symbol('organizationDetail')

export function useOrganizationDetail() {
  const context = inject(organizationDetailKey)
  if (!context) throw new Error('Organization detail is missing.')
  return context
}
