<script setup lang="ts">
import { useOrganizationDetail } from '../organizationDetail'
import OrganizationLedgerTab from './OrganizationLedgerTab.vue'

const { organization, openInvoice } = useOrganizationDetail()
</script>

<template>
  <OrganizationLedgerTab v-if="organization" :organization-id="organization.id" @view="openInvoice" />
</template>
