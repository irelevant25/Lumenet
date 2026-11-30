import { DestroyRef, InjectionToken, Service, inject, signal } from '@angular/core';
import { DeskConnection } from './desk-connection';

/** What the page asks the network with: the browser's fetch; the tests give one of their own. */
export const ALIVE_FETCH = new InjectionToken<typeof fetch>('fetch for /api/alive and the guard', {
  providedIn: 'root',
  factory: () => (input, init) => fetch(input, init),
});

/** How long the desk program may not answer before the page says so (the guard's countdown starts then too). */
export const PATIENCE_MS = 3000;

/** How often the page asks the desk program whether it answers. */
const ASK_EVERY_MS = 1000;

/** What the guard of the desk program says (DeskGuard in the desk program), read from its server on this PC. */
export interface GuardView {
  /** "answering", "silent", "countdown" (secondsLeft runs) or "restarting". */
  readonly state: 'answering' | 'silent' | 'countdown' | 'restarting';
  readonly secondsLeft: number | null;
}

/** Where the guard answers on this PC, as /api/alive tells it. */
interface GuardAddress {
  readonly port: number;
  readonly token: string;
}

/**
 * Whether the desk program answers: the page asks /api/alive every second, which answers only while the
 * desk's clock goes round. A page that is connected and gets no answer for three seconds says so (the
 * window of a desk program that does not respond) and, on the PC, shows the countdown of the guard that
 * restarts it, with Keep waiting and Restart now. Another device cannot reach the guard: it only waits.
 */
@Service()
export class DeskAlive {
  private readonly connection = inject(DeskConnection);
  private readonly fetch = inject(ALIVE_FETCH);
  private readonly destroyRef = inject(DestroyRef);

  /** True while the page is connected but the desk program has not answered for three seconds. */
  readonly stuck = signal(false);

  /** What the guard says while the desk program does not answer; null where it cannot be reached. */
  readonly guard = signal<GuardView | null>(null);

  /** True from the moment the guard said it restarts the desk program until the page is connected again. */
  readonly restarting = signal(false);

  /** True once the desk program said it has a guard (Lumenet.exe, a Raspberry Pi): one that stops is started again. */
  readonly guarded = signal(false);

  private address: GuardAddress | null = null;
  private lastAnswer = Date.now();
  private asking = false;
  private timer: ReturnType<typeof setInterval> | null = null;

  /** Starts asking, once. */
  start(): void {
    if (this.timer !== null || typeof window === 'undefined') return;
    this.timer = setInterval(() => void this.ask(), ASK_EVERY_MS);
    const timer = this.timer;
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  /** One round of asking; the tests call it themselves. */
  async ask(now = Date.now()): Promise<void> {
    if (this.asking) return;
    this.asking = true;
    try {
      if (!this.connection.online()) {
        // not connected: the page says that the desk program is not running, or starts again
        this.lastAnswer = now;
        this.stuck.set(false);
        this.guard.set(null);
        return;
      }

      if (await this.deskAnswers()) {
        this.lastAnswer = now;
        this.stuck.set(false);
        this.guard.set(null);
        this.restarting.set(false);
        return;
      }

      if (now - this.lastAnswer >= PATIENCE_MS) {
        this.stuck.set(true);
        await this.askGuard();
      }
    } finally {
      this.asking = false;
    }
  }

  /** Keep waiting: the guard's countdown gets ten seconds more. */
  async keepWaiting(): Promise<void> {
    await this.tellGuard('wait');
  }

  /** Restart now: the guard ends the desk program, which starts again. */
  async restartNow(): Promise<void> {
    await this.tellGuard('restart');
  }

  // True when /api/alive answers within two seconds that the desk's clock goes round.
  private async deskAnswers(): Promise<boolean> {
    try {
      const answer = await this.fetch('/api/alive', { cache: 'no-store', signal: AbortSignal.timeout(2000) });
      if (!answer.ok) return false;
      const alive = (await answer.json()) as { alive?: boolean; guard?: GuardAddress | null };
      this.address = alive.guard ?? null;
      this.guarded.set(this.address !== null);
      return alive.alive === true;
    } catch {
      return false;
    }
  }

  private async askGuard(): Promise<void> {
    if (!this.address) {
      this.guard.set(null);
      return;
    }
    try {
      const answer = await this.fetch(`http://127.0.0.1:${this.address.port}/guard`, {
        cache: 'no-store',
        signal: AbortSignal.timeout(1000),
      });
      this.takeGuard(answer.ok ? ((await answer.json()) as GuardView) : null);
    } catch {
      this.takeGuard(null);
    }
  }

  private async tellGuard(what: 'wait' | 'restart'): Promise<void> {
    if (!this.address) return;
    const { port, token } = this.address;
    try {
      const answer = await this.fetch(`http://127.0.0.1:${port}/guard/${what}?token=${encodeURIComponent(token)}`, {
        method: 'POST',
        signal: AbortSignal.timeout(1000),
      });
      if (answer.ok) this.takeGuard((await answer.json()) as GuardView);
    } catch {
      // the guard went with the desk program: the page waits for the connection to come back
    }
  }

  private takeGuard(view: GuardView | null): void {
    this.guard.set(view);
    if (view?.state === 'restarting') this.restarting.set(true);
  }
}
