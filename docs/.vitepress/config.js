import { defineConfig } from "vitepress";
import apiSidebar from "../api-sidebar.json" with { type: "json" };

export default defineConfig({
  title: "DapperMatic",
  description:
    "IDbConnection extension methods for DDL operations across multiple database providers",

  base: "/",
  ignoreDeadLinks: true,

  head: [
    ['meta', { name: 'ai-docs', content: 'https://dappermatic.mjczone.com/llms.txt' }],
    ['meta', { name: 'llm-context', content: 'https://dappermatic.mjczone.com/llms-full.txt' }],
    ['link', { rel: 'alternate', type: 'text/plain', href: '/llms.txt', title: 'LLM Quick Reference' }],
    ['link', { rel: 'alternate', type: 'text/plain', href: '/llms-full.txt', title: 'LLM Complete Guide' }],
  ],

  markdown: { theme: { light: "github-light", dark: "github-dark" } },

  themeConfig: {
    logo: "/favicon.ico",

    nav: [
      { text: "Guide", link: "/guide/getting-started" },
      { text: ".NET API", link: "/api/" },
      {
        text: "GitHub",
        link: "https://github.com/mjczone/dappermatic",
      },
    ],

    sidebar: {
      "/guide/": [
        {
          text: "🛠️ Library Usage",
          collapsed: false,
          items: [
            { text: "Getting Started", link: "/guide/getting-started" },
            { text: "Installation", link: "/guide/installation" },
            { text: "Providers", link: "/guide/providers" },
            { text: "Models", link: "/guide/models" },
            { text: "Data Annotations", link: "/guide/data-annotations" },
            { text: "Configuration", link: "/guide/configuration" },
            { text: "Migrations", link: "/guide/migrations" },
            { text: "Errors and Sessions", link: "/guide/errors-and-sessions" },
            { text: "Triggers", link: "/guide/triggers" },
            { text: "Row-Level Security", link: "/guide/row-level-security" },
            { text: "Dapper Type Mapping", link: "/guide/dml-query-support" },
            {
              text: "Extension Methods",
              collapsed: true,
              items: [
                { text: "Overview", link: "/guide/extension-methods/" },
                { text: "General Methods", link: "/guide/extension-methods/general-methods" },
                {
                  text: "Schema & Database",
                  collapsed: true,
                  items: [
                    { text: "Schema Methods", link: "/guide/extension-methods/schema-methods" },
                    { text: "Table Methods", link: "/guide/extension-methods/table-methods" },
                    { text: "Column Methods", link: "/guide/extension-methods/column-methods" },
                    { text: "View Methods", link: "/guide/extension-methods/view-methods" },
                    { text: "Sequence Methods", link: "/guide/extension-methods/sequence-methods" },
                    { text: "Reconciliation Methods", link: "/guide/extension-methods/reconciliation-methods" },
                    { text: "PostgreSQL Methods", link: "/guide/extension-methods/postgresql-methods" },
                    { text: "SQL Server Methods", link: "/guide/extension-methods/sql-server-methods" },
                    { text: "MySQL Methods", link: "/guide/extension-methods/mysql-methods" },
                    { text: "SQLite Methods", link: "/guide/extension-methods/sqlite-methods" },
                  ],
                },
                {
                  text: "Constraints",
                  collapsed: true,
                  items: [
                    { text: "Primary Key Methods", link: "/guide/extension-methods/primary-key-constraint-methods" },
                    { text: "Foreign Key Methods", link: "/guide/extension-methods/foreign-key-constraint-methods" },
                    { text: "Unique Constraint Methods", link: "/guide/extension-methods/unique-constraint-methods" },
                    { text: "Check Constraint Methods", link: "/guide/extension-methods/check-constraint-methods" },
                    { text: "Default Constraint Methods", link: "/guide/extension-methods/default-constraint-methods" },
                  ],
                },
                {
                  text: "Indexes",
                  collapsed: true,
                  items: [
                    { text: "Index Methods", link: "/guide/extension-methods/index-methods" },
                  ],
                },
              ],
            },
            { text: "Testing", link: "/guide/testing" },
          ],
        },
        {
          text: "📚 Common Resources",
          collapsed: true,
          items: [
            { text: "Credits", link: "/guide/credits" },
            { text: "Roadmap", link: "/guide/roadmap" },
            { text: "License", link: "/guide/license" },
          ],
        },
      ],
      ...apiSidebar,
    },

    socialLinks: [
      {
        icon: "github",
        link: "https://github.com/mjczone/dappermatic",
      },
    ],

    search: {
      provider: "local",
    },
  },
});
