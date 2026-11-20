import { NewTicketForm } from "@/components/tickets/NewTicketForm";
import { PageHead } from "@/components/system/PageHead";

export default function NewTicketPage() {
  return (
    <div className="mock-shell mock-tickets" data-testid="new-ticket-page">
      <main className="main">
        <PageHead
          title="New ticket"
          sub="Describe the change and start work."
        />
        <NewTicketForm />
      </main>
    </div>
  );
}
