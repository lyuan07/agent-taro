import { NewTicketForm } from "@/components/tickets/NewTicketForm";
import { PageHead } from "@/components/system/PageHead";

export default function NewTicketPage() {
  return (
    <div className="mock-shell mock-tickets" data-testid="new-ticket-page">
      <main className="main">
        <PageHead
          title="New ticket"
          sub="Already know what needs to change? Send it straight to Agent Taro."
        />
        <NewTicketForm />
      </main>
    </div>
  );
}
