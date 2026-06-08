<template>
  <div class="flex min-h-[72vh] items-center justify-center">
    <div class="flat-panel flex max-w-lg flex-col items-center gap-4 px-8 py-12 text-center">
      <div class="flex h-14 w-14 items-center justify-center rounded-xl bg-neutral-950 text-white">
        <UIcon name="i-heroicons-exclamation-triangle" class="h-8 w-8" />
      </div>
      <div class="space-y-2">
        <p class="flat-kicker">Navigation error</p>
        <h1 class="text-3xl font-semibold tracking-tight text-neutral-950">Page not found</h1>
        <p class="text-sm text-neutral-500">The route does not exist, or the page was moved during the redesign.</p>
      </div>
      <UButton to="/" label="Back to dashboard" color="primary" />
    </div>
  </div>
</template>
