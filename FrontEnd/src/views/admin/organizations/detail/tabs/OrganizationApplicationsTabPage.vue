<script setup lang="ts">
import { computed, ref } from 'vue'
import { Permissions } from '@/lib/permissions'
import { useAuthStore } from '@/stores/auth'
import LinkSuitesDialog from '../../components/dialogs/LinkSuitesDialog.vue'
import { useOrganizationDetail } from '../organizationDetail'
import OrganizationApplicationsTab from './OrganizationApplicationsTab.vue'

const auth = useAuthStore()
const { organization, reload } = useOrganizationDetail()
const linkingSuites = ref(false)
const owner = computed(() => organization.value?.users.find(user => user.isOwner) ?? null)
</script>

<template>
  <template v-if="organization">
    <OrganizationApplicationsTab
      :organization-id="organization.id"
      :applications="organization.applications"
      :can-manage="auth.can(Permissions.OrganizationsCreate)"
      @link="linkingSuites = true"
      @changed="reload"
    />
    <LinkSuitesDialog
      :open="linkingSuites"
      :organization-id="organization.id"
      :organization-name="organization.name"
      :organization-slug="organization.slug"
      :owner-name="owner ? `${owner.firstName} ${owner.lastName}` : ''"
      :owner-email="owner?.email ?? ''"
      @close="linkingSuites = false"
      @linked="reload"
    />
  </template>
</template>
