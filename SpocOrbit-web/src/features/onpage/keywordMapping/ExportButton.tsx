import { Button } from '../../../components/Button';
import { Download } from '../../../components/icons';

// FE-ON-010: Export CSV. BE-ON-010 has no export endpoint, so the button stays disabled rather than offering a flow that cannot work.

export function ExportButton() {
  return (
    <Button type="button" className="so-onpage__btn" disabled title="CSV export is not available yet: the backend has no export endpoint">
      <Download size={16} />Export CSV
    </Button>
  );
}
