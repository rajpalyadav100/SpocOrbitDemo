import { PageHeader } from '../components/PageHeader';
import { Card } from '../components/Card';

/** A "coming with ticket X" screen for foundation destinations without a feature yet. */
export function PlaceholderPage({ title, ticket }: { title: string; ticket: string }) {
  return (
    <>
      <PageHeader
        eyebrow={ticket}
        title={title}
        description="This screen is on the roadmap. The foundation already provides its route, layout, Redux slice and API client — the feature is built on top of them."
      />
      <Card>
        <h3 className="so-card__title">What's ready now</h3>
        <ul className="so-list">
          <li>Route wired into the app shell and navigation</li>
          <li>A dedicated Redux slice registered in the central store</li>
          <li>Typed API client methods to call the backend</li>
          <li>The SpocOrbit theme and shared UI components</li>
        </ul>
      </Card>
    </>
  );
}
