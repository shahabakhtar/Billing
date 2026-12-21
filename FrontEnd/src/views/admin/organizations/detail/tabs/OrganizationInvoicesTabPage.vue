<script setup lang="ts">
import { useOrganizationDetail } from '../organizationDetail'
import OrganizationInvoicesTab from './OrganizationInvoicesTab.vue'

const { organization, reload } = useOrganizationDetail()
</script>

<template>
  <OrganizationInvoicesTab v-if="organization" :organization-id="organization.id" @reload="reload" />
</template>
