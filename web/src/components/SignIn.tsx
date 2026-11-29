import { useState, type FormEvent } from 'react'
import { signIn } from '../api'
import { describe } from '../usePlanner'

interface Props {
  onSignedIn: (session: { username: string }) => void
}

/** The office signs in here. Drivers never see this: their link is all they need. */
export default function SignIn({ onSignedIn }: Props) {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      onSignedIn(await signIn(username.trim(), password))
    } catch (cause) {
      setError(describe(cause))
      setPassword('')
      setBusy(false)
    }
  }

  return (
    <div className="sign-in">
      <header className="masthead">
        <h1>Home to School</h1>
        <p>Plans shared school runs for pupils with special educational needs and disabilities.</p>
        <p className="notice">Every pupil, address and price here is made up.</p>
      </header>

      <form className="section" onSubmit={(event) => void submit(event)} aria-labelledby="sign-in-heading">
        <h2 id="sign-in-heading">Sign in</h2>

        <div className="fields single">
          <label>
            Username
            <input
              type="text"
              autoComplete="username"
              autoCapitalize="none"
              spellCheck={false}
              required
              value={username}
              onChange={(event) => setUsername(event.target.value)}
            />
          </label>
        </div>
        <div className="fields single">
          <label>
            Password
            <input
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
            />
          </label>
        </div>

        {error && (
          <p className="alert" role="alert">
            {error}
          </p>
        )}

        <div className="actions">
          <button type="submit" className="button primary" disabled={busy}>
            {busy ? 'Signing in' : 'Sign in'}
          </button>
        </div>

        <p className="field-help">
          The username is “office” unless it was changed. The password is set when the app is started. If none was
          set, the app made one up and wrote it in its log as it started.
        </p>
        <p className="field-help">Drivers do not sign in. Each driver opens their run sheet from the link the office sends.</p>
      </form>
    </div>
  )
}
