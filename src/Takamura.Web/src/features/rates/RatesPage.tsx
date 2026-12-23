import { Button } from '@mantine/core';
import { PlusIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { formatDate } from '../../lib/month';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { Empty, Loaded, Page } from '../../ui/Page';
import { Pager } from '../../ui/Pager';
import { RateForm } from './RateForm';

type Rate = Schemas['ExchangeRateItem'];

const pageSize = 50;
const digits = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 4 });

/** Córdobas per dollar by day, the same for everyone (UC-007, UC-008). The API says who may change them: it is not known here. */
export function RatesPage() {
  const [page, setPage] = useState(1);
  const [open, setOpen] = useState<{ rate?: Rate } | null>(null);
  const rates = useQuery(queries.rates({ page, pageSize }));
  const remove = useWrite((rate: Rate) => read(api.DELETE('/api/exchange-rates/{date}', { params: { path: { date: rate.date }, header: ifMatch(rate.rowVersion) } })), { done: 'Rate deleted' });

  return (
    <Page title="Exchange rates" lead="How many córdobas one dollar costs on a day. Bills in córdobas convert with the latest rate on or before their date. Only administrators can change rates.">
      <Button style={{ alignSelf: 'start' }} leftSection={<PlusIcon weight="bold" aria-hidden />} onClick={() => setOpen({})}>Record a rate</Button>
      <Loaded query={rates}>
        {(list) =>
          list.items.length === 0 ? (
            <Empty title="No rates yet"><p>Record the first one to convert bills in córdobas.</p></Empty>
          ) : (
            <>
              <div className="table-box">
                <table className="table cards">
                  <thead>
                    <tr>
                      <th scope="col">Date</th>
                      <th scope="col" className="number">Córdobas per dollar</th>
                      <th scope="col"><span className="visually-hidden">Actions</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    {list.items.map((rate) => (
                      <tr key={rate.date}>
                        <th scope="row">{formatDate(rate.date)}</th>
                        <td data-label="Córdobas per dollar" className="number"><strong>C${digits.format(rate.rate)}</strong></td>
                        <td>
                          <div className="row" style={{ justifyContent: 'flex-end' }}>
                            <Button variant="default" aria-label={`Edit rate of ${formatDate(rate.date)}`} onClick={() => setOpen({ rate })}>Edit</Button>
                            <ConfirmButton
                              aria-label={`Delete rate of ${formatDate(rate.date)}`} title="Delete this rate?" confirm="Delete rate" onConfirm={() => remove.mutate(rate)}
                              body="Bills in córdobas from this day use the previous rate. With no earlier rate they count as zero until one is recorded."
                            >
                              Delete
                            </ConfirmButton>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager {...list} onChange={setPage} />
            </>
          )
        }
      </Loaded>
      {open && <RateForm key={open.rate?.date ?? 'new'} rate={open.rate} known={rates.data?.items ?? []} onClose={() => setOpen(null)} />}
    </Page>
  );
}
