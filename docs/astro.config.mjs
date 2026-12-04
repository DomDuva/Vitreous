// @ts-check
import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';
import starlightLinksValidator from 'starlight-links-validator';
import starlightLlmsTxt from 'starlight-llms-txt';
import { existsSync, readFileSync } from 'node:fs';

// The API reference pages and their sidebar come from `npm run api` (DocFX + scripts/api-reference.mjs).
// `npm run build:site` builds without .NET, and then the site has no API reference.
const apiSidebarFile = new URL('./src/content/docs/api/_sidebar.json', import.meta.url);
const apiSidebar = existsSync(apiSidebarFile) ? JSON.parse(readFileSync(apiSidebarFile, 'utf8')) : [];

// The social card for link previews (og:image), also the GitHub social preview. 1280x640.
const socialImage = 'https://domduva.github.io/Vitreous/og.png';

// https://astro.build/config
export default defineConfig({
	// GitHub Pages serves the site from /Vitreous (case-sensitive), so every root-relative
	// link has to include the base. The links validator fails the build when one doesn't.
	site: 'https://domduva.github.io',
	base: '/Vitreous',
	integrations: [
		starlight({
			// "for .NET" tells search engines and assistants which Vitreous this is: on its own the
			// word is eye anatomy. Every page title ends in it ("Quick start | Vitreous for .NET").
			title: 'Vitreous for .NET',
			description:
				'A high-performance, source-generated mediator for .NET 8, 9, 10 and 11, with a Result type, caching, a developer UI, OpenTelemetry and Native AOT support.',
			logo: { src: './src/assets/logo.svg' },
			favicon: '/favicon.svg',
			head: [
				{ tag: 'meta', attrs: { property: 'og:image', content: socialImage } },
				{ tag: 'meta', attrs: { property: 'og:image:width', content: '1280' } },
				{ tag: 'meta', attrs: { property: 'og:image:height', content: '640' } },
				{
					tag: 'meta',
					attrs: {
						property: 'og:image:alt',
						content: 'Vitreous for .NET: a source-generated mediator and MIT-licensed MediatR alternative',
					},
				},
				{ tag: 'meta', attrs: { name: 'twitter:image', content: socialImage } },
			],
			social: [{ icon: 'github', label: 'GitHub', href: 'https://github.com/DomDuva/Vitreous' }],
			editLink: { baseUrl: 'https://github.com/DomDuva/Vitreous/edit/main/docs/' },
			lastUpdated: true,
			customCss: ['./src/styles/custom.css'],
			components: {
				// Adds a NuGet link next to the GitHub icon; Starlight has no NuGet icon.
				SocialIcons: './src/components/SocialIcons.astro',
			},
			plugins: [
				starlightLinksValidator(),
				// /llms.txt, /llms-full.txt and /llms-small.txt, for coding agents pointed at the docs.
				starlightLlmsTxt({
					description:
						'Vitreous is a source-generated, in-process mediator for .NET 8, 9, 10 and 11 and an MIT-licensed alternative to MediatR. Handlers return a first-class `Result` type, dispatch uses no reflection at runtime, and it works with Native AOT.',
					details: [
						'- Install two packages: `Vitreous` (messages, handlers, `Result`, behaviors) and `Vitreous.SourceGeneration` (the generator that writes `AddVitreousHandlers()` and the dispatcher). Reference the generator from the host project only; class libraries reference `Vitreous` alone.',
						'- Messages are `ICommand`, `ICommand<T>`, `IQuery<T>`, `IStreamQuery<T>` and `INotification`. Command and query handlers return `ValueTask<Result>` or `ValueTask<Result<T>>`; expected failures are `Error` values (`Error.NotFound`, `Error.Validation`, `Error.Conflict`, ...), not exceptions.',
						'- Send with `ISender.Send`, publish with `IPublisher.Publish`. Pipeline behaviors wrap every dispatch like middleware.',
						'- Optional packages: `Vitreous.FluentValidation`, `Vitreous.Caching`, `Vitreous.Caching.Redis`, `Vitreous.DevUI` and `Vitreous.Templates` (`dotnet new vitreous-api`, `vitreous-clean` and more).',
						'- The Clean Architecture guidance uses EF Core directly from the Application layer through an `IAppDbContext` interface, with no repository classes.',
					].join('\n'),
					optionalLinks: [
						{ label: 'GitHub repository', url: 'https://github.com/DomDuva/Vitreous' },
						{ label: 'NuGet package', url: 'https://www.nuget.org/packages/Vitreous' },
					],
					// The generated API reference is large; keep it out of llms-small.txt and at the end of llms-full.txt.
					exclude: ['api/**'],
					demote: ['api/**'],
				}),
			],
			sidebar: [
				{ label: 'Getting started', items: [{ autogenerate: { directory: 'getting-started' } }] },
				{ label: 'Concepts', items: [{ autogenerate: { directory: 'concepts' } }] },
				{ label: 'Guides', items: [{ autogenerate: { directory: 'guides' } }] },
				{ label: 'Reference', items: [{ autogenerate: { directory: 'reference' } }] },
				...(apiSidebar.length ? [{ label: 'API reference', collapsed: true, items: apiSidebar }] : []),
				{ label: 'Troubleshooting', slug: 'troubleshooting' },
			],
		}),
	],
});
