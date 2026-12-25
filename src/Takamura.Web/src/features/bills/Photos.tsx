import { ActionIcon, Button, FileButton } from '@mantine/core';
import { CameraIcon, TrashIcon } from '@phosphor-icons/react';
import { useQuery } from '@tanstack/react-query';
import { useCallback, useState } from 'react';
import { api, ApiError, ifMatch, read, type Schemas } from '../../api/client';
import { queries } from '../../api/queries';
import { shrink } from '../../lib/picture';
import classes from './Photos.module.css';

const most = 2;

type Image = Schemas['BillImageSummary'];
type NewPhoto = { key: string; name: string; picture: Blob };

/** What saving the bill will do to its photos: ids to remove and pictures to add. */
export type PhotoChanges = { removed: number[]; added: NewPhoto[] };
export const noChanges: PhotoChanges = { removed: [], added: [] };

/**
 * Applies the changes to a bill already saved (UC-045), removing first to make room. One that fails doesn't stop the others:
 * answers what is still to be done and why.
 */
export async function savePhotos(billId: number, images: Image[], { removed, added }: PhotoChanges) {
  const left: PhotoChanges = { removed: [], added: [] };
  const errors: string[] = [];
  const attempt = async (name: string, send: () => Promise<unknown>, keep: () => void) => {
    try {
      await send();
    } catch (error) {
      keep();
      errors.push(`The bill is saved, but ${name} is not: ${(error as Error).message}`);
    }
  };
  for (const image of images.filter((one) => removed.includes(one.id))) {
    await attempt(
      `removing photo ${image.position}`,
      () => read(api.DELETE('/api/bill-images/{imageId}', { params: { path: { imageId: image.id }, header: ifMatch(image.rowVersion) } })),
      () => left.removed.push(image.id),
    );
  }
  for (const photo of added) {
    const form = new FormData();
    form.append('file', photo.picture, 'photo.jpg');
    await attempt(
      photo.name,
      () => read(api.POST('/api/bills/{billId}/images', { params: { path: { billId } }, body: {}, bodySerializer: () => form })),
      () => left.added.push(photo),
    );
  }
  return { left, error: errors.length > 0 ? new ApiError(0, errors) : null };
}

type Props = { images: Image[]; changes: PhotoChanges; onChange: (changes: PhotoChanges) => void; canWrite: boolean };

/** The pictures of a receipt. Nothing is sent until the bill is saved. */
export function Photos({ images, changes, onChange, canWrite }: Props) {
  const [problem, setProblem] = useState<string | null>(null);
  const kept = images.filter((image) => !changes.removed.includes(image.id));
  const room = most - kept.length - changes.added.length;

  const add = async (files: File[]) => {
    setProblem(files.length > room ? `A bill can have at most ${most} photos` : null);
    const added = [...changes.added];
    for (const file of files.slice(0, room)) {
      try {
        added.push({ key: crypto.randomUUID(), name: file.name, picture: await shrink(file) });
      } catch {
        setProblem(`${file.name} can't be read. Use a JPEG, PNG or WebP`);
      }
    }
    onChange({ ...changes, added });
  };

  return (
    <div className="stack" role="group" aria-label="Photos" style={{ gap: 8 }}>
      <span aria-hidden>Photos <span className="muted small">Up to {most}, of the receipt</span></span>
      {kept.length + changes.added.length > 0 && (
        <div className={classes.list}>
          {kept.map((image) => (
            <Stored key={image.id} image={image} onRemove={canWrite ? () => onChange({ ...changes, removed: [...changes.removed, image.id] }) : undefined} />
          ))}
          {changes.added.map((photo) => (
            <Thumbnail key={photo.key} picture={photo.picture} name={photo.name} onRemove={() => onChange({ ...changes, added: changes.added.filter((one) => one !== photo) })} />
          ))}
        </div>
      )}
      {!canWrite && kept.length === 0 && <p className="muted">No photos.</p>}
      {canWrite && room > 0 && (
        <FileButton multiple accept="image/*" onChange={(files) => void add(files)}>
          {(props) => <Button {...props} type="button" variant="default" style={{ alignSelf: 'start' }} leftSection={<CameraIcon size={18} aria-hidden />}>Add photos</Button>}
        </FileButton>
      )}
      {problem && <p className="notice" data-tone="danger" role="alert">{problem}</p>}
    </div>
  );
}

function Stored({ image, onRemove }: { image: Image; onRemove?: () => void }) {
  const picture = useQuery(queries.billImage(image.id));
  const name = `photo ${image.position}`;
  if (picture.isError) return <div className={classes.photo}><p className="small danger" role="alert">{`Can't show ${name}`}</p></div>;
  return <Thumbnail picture={picture.data} name={name} onRemove={onRemove} />;
}

/**
 * A link to the whole picture, so a viewer can open it although the form is read-only. Its address is for the picture held in
 * memory, while it is on screen: an img pointing at the API couldn't send the token.
 */
function Thumbnail({ picture, name, onRemove }: { picture?: Blob; name: string; onRemove?: () => void }) {
  const show = useCallback((link: HTMLAnchorElement) => {
    const address = URL.createObjectURL(picture!);
    link.href = address;
    link.querySelector('img')!.src = address;
    return () => URL.revokeObjectURL(address);
  }, [picture]);
  return (
    <div className={classes.photo}>
      {picture && <a ref={show} target="_blank" rel="noreferrer" aria-label={`Open ${name}`}><img alt="" /></a>}
      {onRemove && <ActionIcon type="button" variant="default" className={classes.remove} aria-label={`Remove ${name}`} onClick={onRemove}><TrashIcon size={18} /></ActionIcon>}
    </div>
  );
}
