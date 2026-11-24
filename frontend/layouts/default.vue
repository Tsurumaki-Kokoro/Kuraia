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
          style="background: var(--app-accent);"
        >
          <UIcon name="i-heroicons-photo" class="h-4 w-4 text-white" />
        </div>
        <span class="text-sm font-semibold tracking-tight" style="color: var(--app-ink);">
          Illustration Manager
        </span>
      </div>

      <!-- Navigation -->
      <nav class="flat-scroll flex-1 overflow-y-auto px-2 py-3">
        <div v-for="group in navGroups" :key="group.label" class="mb-5">
          <p class="flat-kicker mb-1.5 px-2">{{ group.label }}</p>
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
              <span>{{ item.label }}</span>
            </ULink>
          </div>
        </div>
      </nav>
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
          @click="() => { sidebarOpen = !sidebarOpen }"
        />
        <span class="text-sm font-semibold" style="color: var(--app-ink);">{{ pageTitle }}</span>
        <div class="ml-auto flex items-center gap-1.5">
          <UButton
            :icon="isDark ? 'i-heroicons-sun' : 'i-heroicons-moon'"
            color="neutral"
            variant="ghost"
            size="sm"
            :aria-label="isDark ? 'Switch to light theme' : 'Switch to dark theme'"
            :title="isDark ? 'Light mode' : 'Dark mode'"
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
const sidebarOpen = ref(false)
const isDark = useDark({
  selector: 'html',
  attribute: 'class',
  valueDark: 'dark',
  valueLight: '',
})
const toggleDark = useToggle(isDark)

const navGroups = [
  {
    label: 'Library',
    items: [
      { to: '/', label: 'Overview', icon: 'i-heroicons-squares-2x2' },
      { to: '/illustrations', label: 'Illustrations', icon: 'i-heroicons-photo' },
      { to: '/duplicates', label: 'Duplicates', icon: 'i-heroicons-document-duplicate' },
    ],
  },
  {
    label: 'Catalog',
    items: [
      { to: '/tags', label: 'Tags', icon: 'i-heroicons-tag' },
      { to: '/authors', label: 'Authors', icon: 'i-heroicons-user-group' },
      { to: '/storage', label: 'Storage', icon: 'i-heroicons-folder' },
      { to: '/trash', label: 'Trash', icon: 'i-heroicons-trash' },
    ],
  },
  {
    label: 'Operations',
    items: [
      { to: '/import', label: 'Import', icon: 'i-heroicons-arrow-up-tray' },
    ],
  },
]

const pageTitle = computed(() => {
  const labels: Record<string, string> = {
    '/': 'Overview',
    '/illustrations': 'Illustrations',
    '/illustrations/timeline': 'Timeline',
    '/tags': 'Tags',
    '/authors': 'Authors',
    '/duplicates': 'Duplicates',
    '/storage': 'Storage',
    '/trash': 'Trash',
    '/import': 'Import',
  }
  if (route.path.startsWith('/illustrations/') && route.path !== '/illustrations/timeline') {
    return 'Illustration Detail'
  }

  const base = route.path.split('/').slice(0, 3).join('/')
  return labels[route.path] || labels[base] || 'Illustration Manager'
})
</script>
