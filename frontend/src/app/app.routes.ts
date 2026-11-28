import { inject } from '@angular/core';
import { Router, Routes } from '@angular/router';
import { MainView } from './main/main-view/main-view';

/**
 * The views of the desk, chosen with the links in the top bar. The main view is part of the
 * page from the start; the other one is fetched when it is first opened.
 */
export const routes: Routes = [
  { path: '', pathMatch: 'full', component: MainView, title: 'Lumenet' },
  {
    path: 'console',
    loadComponent: () =>
      import('./console/console-view/console-view').then((file) => file.ConsoleView),
    title: 'Lumenet: console',
  },
  {
    path: 'memories',
    loadComponent: () =>
      import('./memories/memories-view/memories-view').then((file) => file.MemoriesView),
    title: 'Lumenet: memories',
  },
  {
    path: 'sequences',
    loadComponent: () =>
      import('./sequences/sequences-view/sequences-view').then((file) => file.SequencesView),
    title: 'Lumenet: sequences',
  },
  {
    path: 'effects',
    loadComponent: () =>
      import('./effects/effects-view/effects-view').then((file) => file.EffectsView),
    title: 'Lumenet: effects',
  },
  {
    path: 'sounds',
    loadComponent: () => import('./sounds/sounds-view/sounds-view').then((file) => file.SoundsView),
    title: 'Lumenet: sounds',
  },
  {
    path: 'stack',
    loadComponent: () => import('./stack/stack-view/stack-view').then((file) => file.StackView),
    title: 'Lumenet: stack',
  },
  {
    // the stack on paper, opened from the Stack view
    path: 'cue-sheet',
    loadComponent: () => import('./stack/cue-sheet/cue-sheet').then((file) => file.CueSheet),
    title: 'Lumenet: cue sheet',
  },
  {
    path: 'stage',
    loadComponent: () => import('./stage/stage-view/stage-view').then((file) => file.StageView),
    title: 'Lumenet: stage',
  },
  {
    path: 'fixtures',
    loadComponent: () =>
      import('./fixtures/fixtures-view/fixtures-view').then((file) => file.FixturesView),
    title: 'Lumenet: fixtures',
  },
  {
    path: 'notes',
    loadComponent: () => import('./notes/notes-view/notes-view').then((file) => file.NotesView),
    title: 'Lumenet: notes',
  },
  {
    path: 'settings',
    loadComponent: () =>
      import('./settings/settings-view/settings-view').then((file) => file.SettingsView),
    title: 'Lumenet: settings',
  },
  // The keyboard shortcuts had a view of their own until 2026-11-24, MIDI until 2026-11-28; they are tabs
  // of Settings now.
  {
    path: 'keyboard',
    redirectTo: () => inject(Router).createUrlTree(['/settings'], { fragment: 'keyboard' }),
  },
  {
    path: 'midi',
    redirectTo: () => inject(Router).createUrlTree(['/settings'], { fragment: 'midi' }),
  },
  { path: '**', redirectTo: '' },
];
