import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import { api } from '@/api/http'

export type FeatureKind = 'Boolean' | 'Quota'
export type FeatureDisabledReason = 'Maintenance' | 'Incident' | 'Security' | 'Deprecated' | 'Other'

/** A product customers subscribe to (`ApplicationDto`). Applications are set up in code. */
export interface Application {
  id: string
  code: string
  name: string
  description: string
  isActive: boolean
  featureCount: number
  /** Features disabled right now; a disable whose end time has passed is not counted. */
  disabledFeatureCount: number
}

/** One feature of an application (`ApplicationFeatureDto`). The disable fields are set only while it is disabled. */
export interface ApplicationFeature {
  id: string
  code: string
  name: string
  description: string
  kind: FeatureKind
  unitLabel: string
  isMandatory: boolean
  /** The feature a plan must include for this one to be included. While the parent is disabled, this one is off too. */
  parentFeatureId?: string | null
  isDisabled: boolean
  disabledReason?: FeatureDisabledReason | null
  disabledMessage?: string | null
  disabledUntil?: string | null
  disabledAt?: string | null
  disabledByName?: string | null
}

/** An application with its features in order (`ApplicationDetailsDto`). */
export interface ApplicationDetails {
  id: string
  code: string
  name: string
  description: string
  isActive: boolean
  features: ApplicationFeature[]
}

/** One disable or enable of a feature (`ApplicationFeatureHistoryDto`). */
export interface FeatureHistoryEntry {
  id: string
  /** EnabledAutomatically: the end time passed and the background job enabled it. */
  change: 'Disabled' | 'Enabled' | 'EnabledAutomatically'
  reason?: FeatureDisabledReason | null
  message?: string | null
  until?: string | null
  changedAt: string
  /** Empty when the change was automatic. */
  changedByName?: string | null
}

export interface DisableFeatureRequest {
  reason: FeatureDisabledReason
  /** Shown to customers. Required when the reason is Other. */
  message?: string
  /** UTC ISO time in the future; the feature counts as enabled again after it. */
  until?: string
}

export type ApplicationSort = 'name'
export type ApplicationListState = ListState<Record<string, never>, ApplicationSort>

const base = '/api/admin/applications'
const application = (id: string) => `${base}/${encodeURIComponent(id)}`
const feature = (applicationId: string, featureId: string) => `${application(applicationId)}/features/${encodeURIComponent(featureId)}`

/** POST /api/admin/applications/list: one page of applications in their set order. Search matches name or code. Needs `read_applications`. */
export function listApplications(state: ApplicationListState) {
  return api.post<PaginatedResponse<Application>>(`${base}/list`, { pageNumber: state.page, pageSize: state.size, searchTerm: state.search.trim() || undefined })
}

/** GET /api/admin/applications/{id}: the application with its features. Needs `read_applications`. */
export function getApplication(id: string) {
  return api.get<ApplicationDetails>(application(id))
}

/** GET …/features/{featureId}/history: every disable and enable, newest first. Needs `read_applications`. */
export function getFeatureHistory(applicationId: string, featureId: string) {
  return api.get<FeatureHistoryEntry[]>(`${feature(applicationId, featureId)}/history`)
}

/**
 * PUT …/features/{featureId}/disable: switches the feature off for every organization, or replaces the reason
 * and message of one already disabled. Needs `disable_application_features`. Errors carry the key `Reason`,
 * `Message` or `Until`; a required feature or one of an inactive application is refused without a key.
 */
export function disableFeature(applicationId: string, featureId: string, request: DisableFeatureRequest) {
  return api.put<ApplicationDetails>(`${feature(applicationId, featureId)}/disable`, request)
}

/** PUT …/features/{featureId}/enable. Needs `disable_application_features`. */
export function enableFeature(applicationId: string, featureId: string) {
  return api.put<ApplicationDetails>(`${feature(applicationId, featureId)}/enable`)
}
