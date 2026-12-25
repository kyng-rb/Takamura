/**
 * The row a form was opened with, as the list has it now. A form saves with this one's version: after someone else's change the
 * list is read again, and the version it was opened with would be refused every time (C10). One that left the list stays as it was.
 */
export const current = <Row,>(rows: readonly Row[] | undefined, opened: Row, key: (row: Row) => unknown) => rows?.find((row) => key(row) === key(opened)) ?? opened;
