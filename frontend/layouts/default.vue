<template>
  <div class="app-shell">
    <!-- Mobile overlay -->
    <div
      v-if="sidebarOpen"
      class="fixed inset-0 z-40 bg-black/25 lg:hidden"
      @click="sidebarOpen = false"
    />

    <!-- Sidebar -->
    <aside
      :class="[
        'fixed inset-y-0 left-0 z-50 flex w-[15rem] shrink-0 flex-col lg:static lg:translate-x-0',
        sidebarOpen ? 'translate-x-0' : '-translate-x-full',
      ]"
      style="border-right: 1px solid var(--app-border); background: var(--app-surface); transition: transform 180ms ease;"
    >
      <!-- Brand -->
      <div
        class="flex h-[52px] shrink-0 items-center gap-2.5 px-4"
        style="border-bottom: 1px solid var(--app-border);"
      >
        <div
          class="flex h-7 w-7 shrink-0 items-center justify-center rounded-md"
          style="background: var(--app-accent); color: var(--app-accent-fg);"
        >
          <UIcon name="i-heroicons-photo" class="h-4 w-4" />
        </div>
        <span class="text-sm font-semibold" style="color: var(--app-ink);">{{ t('nav.brand') }}</span>
      </div>

      <!-- Navigation -->
      <nav class="flat-scroll flex-1 overflow-y-auto px-2 py-3">
        <div v-for="group in navGroups" :key="group.label" class="mb-5">
          <p class="mb-1.5 px-2 text-[11px] font-semibold tracking-wide" style="color: var(--app-muted);">{{ group.label }}</p>
          <div class="space-y-px">
            <ULink
              v-for="item in group.items"
              :key="item.to"
              :to="item.to"
              active-class="nav-link-active"
              inactive-class="nav-link-inactive"
              class="nav-link flex items-center gap-2.5 rounded-md px-2 py-[7px] text-[13px] font-medium"
              @click="sidebarOpen = false"
            >
              <UIcon :name="item.icon" class="h-[15px] w-[15px] shrink-0" />
              <span class="flex-1 truncate">{{ item.label }}</span>
              <span
                v-if="item.to === '/import' && activeJobs.length"
                class="inline-flex items-center gap-1 rounded-full px-1.5 py-0.5 font-mono text-[10px] font-semibold"
                style="background: color-mix(in srgb, var(--app-accent) 14%, transparent); color: var(--app-accent);"
              >
                <span class="h-1.5 w-1.5 animate-pulse rounded-full" style="background: var(--app-accent);" />
                {{ activeJobs.length }}
              </span>
            </ULink>
          </div>
        </div>
      </nav>

      <!-- Global active job indicator -->
      <div
        v-if="primaryActiveJob"
        class="shrink-0 p-2.5"
        style="border-top: 1px solid var(--app-border); background: var(--app-surface-sub);"
      >
        <NuxtLink
          to="/import"
          class="block rounded-lg border p-2.5 transition hover:border-[var(--app-accent)]"
          style="border-color: var(--app-border); background: var(--app-surface);"
          @click="sidebarOpen = false"
        >
          <div class="flex items-center justify-between gap-2 text-xs">
            <span class="inline-flex items-center gap-1.5 font-semibold" style="color: var(--app-ink);">
              <UIcon name="i-heroicons-arrow-path" class="h-3.5 w-3.5 animate-spin" style="color: var(--app-accent);" />
              {{ t(`import.jobTypes.${primaryActiveJob.jobType}`) }}
            </span>
            <span class="font-mono text-[11px] tabular-nums" style="color: var(--app-muted);">
              {{ activeProgressPercent }}%
            </span>
          </div>
          <div class="mt-1.5 h-1.5 w-full overflow-hidden rounded-full" style="background: var(--app-border);">
            <div
              class="h-full rounded-full transition-all duration-300"
              style="background: var(--app-accent);"
              :style="{ width: `${activeProgressPercent}%` }"
            />
          </div>
          <p v-if="primaryActiveJob.currentItemLabel" class="mt-1 truncate font-mono text-[10px]" style="color: var(--app-muted);">
            {{ primaryActiveJob.currentItemLabel }}
          </p>
        </NuxtLink>
      </div>
    </aside>

    <!-- Main area -->
    <div class="flex min-h-0 min-w-0 flex-1 flex-col">
      <!-- Top header bar -->
      <header
        class="flex h-[52px] shrink-0 items-center gap-3 px-4 md:px-6"
        style="border-bottom: 1px solid var(--app-border); background: color-mix(in srgb, var(--app-surface) 92%, transparent);"
      >
        <UButton
          icon="i-heroicons-bars-3"
          color="neutral"
          variant="ghost"
          size="sm"
          class="lg:hidden"
          :aria-label="sidebarOpen ? t('common.close') : t('nav.brand')"
          @click="() => { sidebarOpen = !sidebarOpen }"
        />
        <span class="min-w-0 truncate text-sm font-semibold" style="color: var(--app-ink);">{{ pageTitle }}</span>
        <div class="ml-auto flex shrink-0 items-center gap-1 sm:gap-1.5">
          <CommonTagSourceSwitcher compact hide-label-on-mobile />
          <span class="mx-1 h-4 w-px shrink-0" style="background: var(--app-border);" />
          <UDropdownMenu :items="localeMenuItems">
            <UButton
              icon="i-heroicons-language"
              :label="currentLocaleLabel"
              color="neutral"
              variant="ghost"
              size="sm"
              :ui="{ label: 'hidden sm:inline' }"
              :aria-label="t('nav.switchLanguage')"
              :title="t('nav.switchLanguage')"
            />
          </UDropdownMenu>
          <UButton
            :icon="isDark ? 'i-heroicons-sun' : 'i-heroicons-moon'"
            color="neutral"
            variant="ghost"
            size="sm"
            :aria-label="isDark ? t('nav.lightMode') : t('nav.darkMode')"
            :title="isDark ? t('nav.lightMode') : t('nav.darkMode')"
            @click="() => { toggleDark() }"
          />
        </div>
      </header>

      <!-- Page -->
      <main class="flat-scroll flex-1 overflow-y-auto px-4 py-4 md:px-6 md:py-6">
        <NuxtPage />
      </main>
    </div>
  </div>
</template>

<script setup lang="ts">
import { useDark, useToggle } from '@vueuse/core'

const route = useRoute()
const { t, locale, locales, setLocale } = useI18n()
const { activeJobs, startGlobalPolling, stopGlobalPolling } = useActiveJobs()
const sidebarOpen = ref(false)

const primaryActiveJob = computed(() => activeJobs.value[0] ?? null)
const activeProgressPercent = computed(() => {
  const job = primaryActiveJob.value
  if (!job || !job.totalItems) return 0
  return Math.min(100, Math.round((job.processedItems / job.totalItems) * 100))
})

onMounted(() => {
  startGlobalPolling()
})

onBeforeUnmount(() => {
  stopGlobalPolling()
})
const isDark = useDark({
  selector: 'html',
  attribute: 'class',
  valueDark: 'dark',
  valueLight: '',
})
const toggleDark = useToggle(isDark)

const currentLocaleLabel = computed(() => {
  const entry = locales.value.find(item => typeof item !== 'string' && item.code === locale.value)
  return typeof entry === 'object' && entry?.name ? entry.name : locale.value
})

const localeMenuItems = computed(() => [
  locales.value
    .filter((item): item is { code: 'en' | 'ja' | 'zh-CN'; name?: string } => typeof item !== 'string')
    .map(item => ({
      label: item.name || item.code,
      icon: locale.value === item.code ? 'i-heroicons-check' : undefined,
      onSelect: () => {
        void setLocale(item.code)
      },
    })),
])

const navGroups = computed(() => [
  {
    label: t('nav.groups.library'),
    items: [
      { to: '/', label: t('nav.items.overview'), icon: 'i-heroicons-squares-2x2' },
      { to: '/illustrations', label: t('nav.items.illustrations'), icon: 'i-heroicons-photo' },
      { to: '/duplicates', label: t('nav.items.duplicates'), icon: 'i-heroicons-document-duplicate' },
    ],
  },
  {
    label: t('nav.groups.catalog'),
    items: [
      { to: '/tags', label: t('nav.items.tags'), icon: 'i-heroicons-tag' },
      { to: '/authors', label: t('nav.items.authors'), icon: 'i-heroicons-user-group' },
      { to: '/storage', label: t('nav.items.storage'), icon: 'i-heroicons-folder' },
      { to: '/trash', label: t('nav.items.trash'), icon: 'i-heroicons-trash' },
    ],
  },
  {
    label: t('nav.groups.operations'),
    items: [
      { to: '/import', label: t('nav.items.import'), icon: 'i-heroicons-arrow-up-tray' },
      { to: '/settings', label: t('nav.items.settings'), icon: 'i-heroicons-cog-6-tooth' },
    ],
  },
])

const pageTitle = computed(() => {
  const labels: Record<string, string> = {
    '/': t('nav.items.overview'),
    '/illustrations': t('nav.items.illustrations'),
    '/illustrations/timeline': t('nav.items.illustrations'),
    '/tags': t('nav.items.tags'),
    '/authors': t('nav.items.authors'),
    '/duplicates': t('nav.items.duplicates'),
    '/storage': t('nav.items.storage'),
    '/trash': t('nav.items.trash'),
    '/import': t('nav.items.import'),
    '/settings': t('nav.items.settings'),
  }
  if (route.path.startsWith('/illustrations/') && route.path !== '/illustrations/timeline') {
    return t('nav.detailTitle')
  }

  const base = route.path.split('/').slice(0, 3).join('/')
  return labels[route.path] || labels[base] || t('nav.brand')
})
</script>
