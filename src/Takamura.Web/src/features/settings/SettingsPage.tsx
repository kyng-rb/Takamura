import { Button, Radio, TextInput } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api, ifMatch, read, type Schemas } from '../../api/client';
import { queries, useWrite } from '../../api/queries';
import { signOut } from '../../auth/session';
import { palettes, resolvePalette, SYSTEM, type Palette } from '../../theme/palettes';
import { useThemeChoice } from '../../theme/ThemeProvider';
import { FormErrors } from '../../ui/FormModal';
import { Loaded, Page } from '../../ui/Page';
import classes from './SettingsPage.module.css';

export function SettingsPage() {
  const me = useQuery(queries.me());
  return (
    <Page title="Settings">
      <Colors />
      <section className="stack" aria-label="Profile" style={{ maxWidth: 520 }}>
        <h2 className="section-title">Profile</h2>
        <Loaded query={me}>{(data) => <NameForm key={data.rowVersion} me={data} />}</Loaded>
      </section>
      <Button variant="default" style={{ alignSelf: 'start' }} onClick={() => void signOut()}>Sign out</Button>
    </Page>
  );
}

/** The color profile of this device. */
function Colors() {
  const { choice, choose } = useThemeChoice();
  const known = palettes.some((palette) => palette.id === choice) ? choice : SYSTEM;
  return (
    <Radio.Group value={known} onChange={choose} label="Color profile" description="Kept on this device." styles={{ label: { fontSize: 20, fontWeight: 700 } }}>
      <div className={classes.palettes}>
        <Option id={SYSTEM} name="Match my device" note="Cobalt by day, Midnight when the device is dark" samples={[resolvePalette(SYSTEM, false), resolvePalette(SYSTEM, true)]} />
        {palettes.map((palette) => (
          <Option key={palette.id} id={palette.id} name={palette.name} note={palette.scheme === 'dark' ? 'Dark' : 'Light'} samples={[palette]} />
        ))}
      </div>
    </Radio.Group>
  );
}

function Option({ id, name, note, samples }: { id: string; name: string; note: string; samples: Palette[] }) {
  return (
    <Radio.Card value={id} className={classes.card} aria-label={`${name}. ${note}`}>
      <span className={classes.sample} aria-hidden>
        {samples.map(({ id: key, colors, envelopes }) => (
          <span key={key} style={{ background: colors.bg }}>
            <i style={{ background: colors.header }}><b style={{ background: colors.accent }} /></i>
            {envelopes.slice(0, 4).map(([ground]) => <em key={ground} style={{ background: ground }} />)}
          </span>
        ))}
      </span>
      <span className="row" style={{ flexWrap: 'nowrap' }}>
        <Radio.Indicator />
        <span><strong>{name}</strong><br /><span className="muted small">{note}</span></span>
      </span>
    </Radio.Card>
  );
}

function NameForm({ me }: { me: Schemas['RetrieveMeOutput'] }) {
  const [displayName, setDisplayName] = useState(me.displayName);
  const save = useWrite(() => read(api.PATCH('/api/me', { params: { header: ifMatch(me.rowVersion) }, body: { displayName } })), { done: 'Name saved', quiet: true });
  return (
    <form
      className="stack"
      onSubmit={(event) => {
        event.preventDefault();
        save.mutate(undefined);
      }}
    >
      <TextInput label="Your name" description={`Shown to the people you share a budget with. You sign in as ${me.email}.`} value={displayName} onChange={(event) => setDisplayName(event.currentTarget.value)} />
      {save.error && <FormErrors error={save.error} />}
      <Button type="submit" style={{ alignSelf: 'start' }} loading={save.isPending} disabled={displayName === me.displayName}>Save name</Button>
    </form>
  );
}
