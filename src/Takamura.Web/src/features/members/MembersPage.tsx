import { Select } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { useBudget } from '../../app/budget-context';
import { formatMoment } from '../../lib/month';
import { ConfirmButton } from '../../ui/ConfirmButton';
import { Loaded, Page } from '../../ui/Page';
import { Invitations } from './Invitations';

type Member = Schemas['MemberItem'];

const roles = ['Editor', 'Viewer'];

/** Who has access to the budget, and what each one may do (UC-005). */
export function MembersPage() {
  const { budgetId, budget, isOwner } = useBudget();
  const members = useQuery(queries.members(budgetId));
  const me = useQuery(queries.me());
  const mine = members.data?.find((member) => member.userId === me.data?.id);

  return (
    <Page name={`Members, ${budget.title}`} title="Members" lead={isOwner ? 'Choose who can read or edit this budget. Only you can change this list.' : 'The people who share this budget.'}>
      {mine && !isOwner && <Leave member={mine} title={budget.title} />}
      <Loaded query={members}>{(list) => <Table members={list} isOwner={isOwner} />}</Loaded>
      {isOwner && <Invitations budgetId={budgetId} />}
    </Page>
  );
}

function Table({ members, isOwner }: { members: Member[]; isOwner: boolean }) {
  const { budgetId } = useBudget();
  const changeRole = useWrite(({ member, role }: { member: Member; role: string }) =>
    read(api.PATCH('/api/members/{memberId}', { params: { path: { memberId: member.memberId }, header: ifMatch(member.rowVersion) }, body: { role } })), { done: 'Role changed' });
  const remove = useWrite((member: Member) => read(api.DELETE('/api/members/{memberId}', { params: { path: { memberId: member.memberId }, header: ifMatch(member.rowVersion) } })), { done: 'Member removed' });
  const transfer = useWrite((member: Member) => read(api.POST('/api/budgets/{budgetId}/transfer-ownership', { params: { path: { budgetId } }, body: { userId: member.userId } })), { done: 'Ownership transferred' });
  return (
    <div className="table-box">
      <table className="table cards">
        <thead>
          <tr>
            <th scope="col">Name</th>
            <th scope="col">Email</th>
            <th scope="col">Role</th>
            <th scope="col">Joined</th>
            {isOwner && <th scope="col"><span className="visually-hidden">Actions</span></th>}
          </tr>
        </thead>
        <tbody>
          {members.map((member) => {
            const others = isOwner && member.role !== 'Owner';
            return (
              <tr key={member.memberId}>
                <th scope="row">{member.displayName}</th>
                <td data-label="Email">{member.email}</td>
                <td data-label="Role">
                  {others ? (
                    <Select aria-label={`Role of ${member.displayName}`} data={roles} value={member.role} allowDeselect={false} w={130} onChange={(role) => role && role !== member.role && changeRole.mutate({ member, role })} />
                  ) : (
                    <span className={member.role === 'Owner' ? 'badge' : undefined} data-tone={member.role === 'Owner' ? 'solid' : undefined}>{member.role}</span>
                  )}
                </td>
                <td data-label="Joined">{formatMoment(member.joinedAt)}</td>
                {isOwner && (
                  <td>
                    {others && (
                      <div className="row" style={{ justifyContent: 'flex-end' }}>
                        <ConfirmButton
                          tone="solid" aria-label={`Make ${member.displayName} the owner`} title={`Make ${member.displayName} the owner?`} confirm="Transfer ownership" onConfirm={() => transfer.mutate(member)}
                          body={`${member.displayName} becomes the owner and you become an editor. Only the new owner will be able to invite people, change roles or take this back.`}
                        >
                          Make owner
                        </ConfirmButton>
                        <ConfirmButton aria-label={`Remove ${member.displayName}`} title={`Remove ${member.displayName}?`} confirm="Remove member" onConfirm={() => remove.mutate(member)}
                          body={`${member.displayName} loses access to this budget right away. What they recorded stays, and you can invite them again.`}
                        >
                          Remove
                        </ConfirmButton>
                      </div>
                    )}
                  </td>
                )}
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

function Leave({ member, title }: { member: Member; title: string }) {
  const navigate = useNavigate();
  const leave = useWrite(() => read(api.DELETE('/api/members/{memberId}', { params: { path: { memberId: member.memberId }, header: ifMatch(member.rowVersion) } })), {
    done: 'You left the budget',
    onDone: () => void navigate({ to: '/' }),
  });
  return (
    <div className="row" style={{ justifyContent: 'flex-end' }}>
      <ConfirmButton title="Leave this budget?" confirm="Leave" onConfirm={() => leave.mutate(undefined)} body={`You lose access to ${title}. What you recorded stays, and the owner can invite you again.`}>
        Leave budget
      </ConfirmButton>
    </div>
  );
}
