import { useState } from 'react';
import { useLocation, useNavigate } from 'react-router';
import { clientApi } from '../../api/charter';
import type { SearchCriteria } from '../../api/charter';
import { useAlert } from '../../context/AlertContext';
import { useCharterAuth } from '../../context/CharterAuthContext';
import { formatApiError } from '../../utils/formatApiError';

/**
 * "Request Quotation" from a search result: sign in as a client if needed, submit the search as a
 * charter request (the server re-ranks it), ask the chosen vessel's company for a quotation and
 * open the request page.
 */
export function useQuoteFlow() {
  const { user, hasRole } = useCharterAuth();
  const alert = useAlert();
  const navigate = useNavigate();
  const location = useLocation();
  const [busyVessel, setBusyVessel] = useState<string | null>(null);

  const start = async (criteria: SearchCriteria, vesselId: string) => {
    if (!user) {
      alert.info('Sign in or create an account to request a quotation.');
      void navigate('/charter/signin', { state: { from: location.pathname + location.search } });
      return;
    }
    if (!hasRole('Client')) {
      // That page adds chartering to this account, then opens the request filled in.
      void navigate('/charter/request/new', { state: { criteria } });
      return;
    }

    setBusyVessel(vesselId);
    try {
      const request = await clientApi.createRequest({ ...criteria, submit: true });
      const match = request.matches?.find((m) => m.vessel?.id === vesselId);
      if (match) {
        await clientApi.requestQuotation(request.id, match.id);
        alert.success('Quotation requested. The company has been notified.');
      } else {
        alert.warning('That vessel is no longer available for these dates. Here are the current options.');
      }
      void navigate(`/charter/requests/${request.id}`);
    } catch (e) {
      alert.error(formatApiError(e));
    } finally {
      setBusyVessel(null);
    }
  };

  return { start, busyVessel };
}
