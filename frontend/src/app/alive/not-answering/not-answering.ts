import { Component, inject } from '@angular/core';
import { DeskAlive } from '../../desk/desk-alive';
import { LampButton } from '../../shared/lamp-button/lamp-button';

/**
 * The window of a desk program that does not respond: the page is connected, but the desk program has
 * not answered for three seconds. On the PC the guard beside it counts down seven seconds and then
 * restarts it; Keep waiting gives it ten seconds more each time, Restart now restarts it at once. Another
 * device, and a desk program without a guard (run.cmd), only wait.
 */
@Component({
  imports: [LampButton],
  selector: 'lm-not-answering',
  styleUrl: './not-answering.css',
  templateUrl: './not-answering.html',
})
export class NotAnswering {
  protected readonly alive = inject(DeskAlive);

  protected keepWaiting(): void {
    void this.alive.keepWaiting();
  }

  protected restartNow(): void {
    void this.alive.restartNow();
  }
}
