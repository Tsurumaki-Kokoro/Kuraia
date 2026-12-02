export default defineNuxtConfig({
  ssr: false,
  css: ['~/assets/css/main.css'],

  modules: [
    '@nuxt/ui',
    '@pinia/nuxt',
    '@vueuse/nuxt',
    '@nuxtjs/i18n',
  ],

  i18n: {
    strategy: 'no_prefix',
    defaultLocale: 'en',
    langDir: 'locales',
    locales: [
      { code: 'en', language: 'en-US', name: 'English', file: 'en.json' },
      { code: 'ja', language: 'ja-JP', name: '日本語', file: 'ja.json' },
      { code: 'zh-CN', language: 'zh-CN', name: '简体中文', file: 'zh-CN.json' },
    ],
    detectBrowserLanguage: {
      useCookie: true,
      cookieKey: 'kuraia_locale',
      fallbackLocale: 'en',
      alwaysRedirect: false,
    },
  },

  components: [
    {
      path: '~/components',
      pathPrefix: false,
    },
  ],

  vite: {
    server: {
      proxy: {
        '/api': {
          target: 'http://localhost:5194',
          changeOrigin: true,
        },
        '/health': {
          target: 'http://localhost:5194',
          changeOrigin: true,
        },
      },
    },
  },

  fonts: {
    provider: 'bunny'
  },

  typescript: {
    strict: true,
  },

  app: {
    head: {
      title: 'Kuraia',
      link: [
        { rel: 'icon', type: 'image/svg+xml', href: '/favicon.svg' },
      ],
      meta: [
        { name: 'viewport', content: 'width=device-width, initial-scale=1' },
      ],
    },
  },

  compatibilityDate: '2025-04-01',

  nitro: {
    prerender: {
      concurrency: 1,
      crawlLinks: false,
    },
  },
})
