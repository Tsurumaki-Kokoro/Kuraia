<template>
  <div class="flat-page">
    <PageHeader
      :title="t('settings.title')"
      :eyebrow="t('settings.eyebrow')"
      :description="t('settings.description')"
    />

    <div class="grid gap-4 lg:grid-cols-[220px_minmax(0,1fr)] lg:items-start">
      <nav
        class="flat-panel flex gap-1 overflow-x-auto p-2 lg:sticky lg:top-4 lg:flex-col"
        :aria-label="t('settings.title')"
      >
        <button
          v-for="tab in tabs"
          :key="tab.key"
          type="button"
          class="flex shrink-0 items-center gap-2.5 rounded-md px-3 py-2 text-left text-[13px] font-medium transition"
          :class="activeTab === tab.key ? 'nav-link-active' : 'nav-link-inactive'"
          :aria-current="activeTab === tab.key ? 'page' : undefined"
          @click="selectTab(tab.key)"
        >
          <UIcon :name="tab.icon" class="h-4 w-4 shrink-0" />
          <span class="whitespace-nowrap">{{ tab.label }}</span>
        </button>
      </nav>

      <div class="min-w-0">
        <SettingsGeneralTab v-if="activeTab === 'general'" />
        <SettingsGlossaryTab v-else-if="activeTab === 'glossary'" />
        <SettingsAboutTab v-else-if="activeTab === 'about'" :settings="settings" />

        <template v-else>
          <div v-if="pending && !settings" class="space-y-4">
            <USkeleton class="h-44 rounded-lg" />
            <USkeleton class="h-44 rounded-lg" />
          </div>

          <EmptyState
            v-else-if="error && !settings"
            icon="i-heroicons-exclamation-triangle"
            :title="t('settings.failedTitle')"
            :description="t('settings.failedDesc')"
          >
            <template #actions>
              <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="() => { refresh() }" />
            </template>
          </EmptyState>

          <template v-else-if="settings">
            <SettingsAutomationTab
              v-if="activeTab === 'automation'"
              :settings="settings"
              @updated="onSettingsUpdated"
            />
            <SettingsTaggingTab
              v-else-if="activeTab === 'tagging'"
              :settings="settings"
              @updated="onSettingsUpdated"
            />
            <SettingsPixivTab
              v-else-if="activeTab === 'pixiv'"
              :settings="settings"
              @updated="onSettingsUpdated"
            />
            <SettingsSystemTab
              v-else-if="activeTab === 'system'"
              :settings="settings"
              :refreshing="pending"
              @refresh="() => { refresh() }"
            />
          </template>
        </template>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { RuntimeSettingsDto } from '~/types/api'

type SettingsTabKey = 'general' | 'automation' | 'tagging' | 'pixiv' | 'glossary' | 'system' | 'about'

const route = useRoute()
const router = useRouter()
const { t } = useI18n()

const validTabs = new Set<SettingsTabKey>(['general', 'automation', 'tagging', 'pixiv', 'glossary', 'system', 'about'])

const activeTab = computed<SettingsTabKey>(() => {
  const raw = typeof route.query.tab === 'string' ? route.query.tab : ''
  return validTabs.has(raw as SettingsTabKey) ? (raw as SettingsTabKey) : 'general'
})

const tabs = computed<Array<{ key: SettingsTabKey; label: string; icon: string }>>(() => [
  { key: 'general', label: t('settings.tabs.general'), icon: 'i-heroicons-adjustments-horizontal' },
  { key: 'automation', label: t('settings.tabs.automation'), icon: 'i-heroicons-clock' },
  { key: 'tagging', label: t('settings.tabs.tagging'), icon: 'i-heroicons-sparkles' },
  { key: 'pixiv', label: t('settings.tabs.pixiv'), icon: 'i-heroicons-globe-alt' },
  { key: 'glossary', label: t('settings.tabs.glossary'), icon: 'i-heroicons-book-open' },
  { key: 'system', label: t('settings.tabs.system'), icon: 'i-heroicons-cpu-chip' },
  { key: 'about', label: t('settings.tabs.about'), icon: 'i-heroicons-information-circle' },
])

const { data: settings, pending, error, refresh } = useLazyFetch<RuntimeSettingsDto>('/api/settings')

function selectTab(key: SettingsTabKey) {
  void router.replace({
    query: {
      ...route.query,
      tab: key === 'general' ? undefined : key,
    },
  })
}

function onSettingsUpdated(next: RuntimeSettingsDto) {
  settings.value = next
}
</script>
