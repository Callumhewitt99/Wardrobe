import { Routes } from '@angular/router';
import { ownerGuard, unsavedGuard } from './auth/session';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./auth/login').then((module) => module.Login),
    title: 'Threadkeep · Sign in',
  },
  {
    path: '',
    pathMatch: 'full',
    canActivate: [ownerGuard],
    loadComponent: () => import('./home/home').then((module) => module.Home),
    title: 'Threadkeep · Today',
  },
  {
    path: 'wardrobe',
    canActivate: [ownerGuard],
    loadComponent: () => import('./wardrobe/wardrobe-page').then((module) => module.WardrobePage),
    title: 'Threadkeep · Wardrobe',
  },
  {
    path: 'wardrobe/add',
    canActivate: [ownerGuard],
    loadComponent: () => import('./wardrobe/upload-page').then((module) => module.UploadPage),
    title: 'Threadkeep · Add clothing',
  },
  {
    path: 'wardrobe/statistics',
    canActivate: [ownerGuard],
    loadComponent: () =>
      import('./wardrobe/wardrobe-statistics').then((module) => module.WardrobeStatistics),
    title: 'Threadkeep · Wear statistics',
  },
  {
    path: 'wardrobe/:id',
    canActivate: [ownerGuard],
    canDeactivate: [unsavedGuard],
    loadComponent: () => import('./wardrobe/item-page').then((module) => module.ItemPage),
    title: 'Threadkeep · Clothing detail',
  },
  {
    path: 'stylist',
    canActivate: [ownerGuard],
    loadComponent: () => import('./stylist/stylist-page').then((module) => module.StylistPage),
    title: 'Threadkeep · Stylist',
  },
  {
    path: 'outfits',
    canActivate: [ownerGuard],
    loadComponent: () => import('./stylist/outfits-page').then((module) => module.OutfitsPage),
    title: 'Threadkeep · Saved looks',
  },
  {
    path: 'outfits/:id',
    canActivate: [ownerGuard],
    canDeactivate: [unsavedGuard],
    loadComponent: () =>
      import('./stylist/saved-outfit-page').then((module) => module.SavedOutfitPage),
    title: 'Threadkeep · Saved look',
  },
  {
    path: 'trips',
    pathMatch: 'full',
    canActivate: [ownerGuard],
    loadComponent: () => import('./trips/trips-page').then((module) => module.TripsPage),
    title: 'Threadkeep · Trips',
  },
  {
    path: 'trips/new',
    canActivate: [ownerGuard],
    canDeactivate: [unsavedGuard],
    loadComponent: () => import('./trips/trip-create-page').then((module) => module.TripCreatePage),
    title: 'Threadkeep · New trip',
  },
  {
    path: 'trips/:id',
    canActivate: [ownerGuard],
    canDeactivate: [unsavedGuard],
    loadComponent: () => import('./trips/trip-page').then((module) => module.TripPage),
    title: 'Threadkeep · Trip',
  },
  {
    path: 'settings',
    canActivate: [ownerGuard],
    canDeactivate: [unsavedGuard],
    loadComponent: () => import('./settings/settings-page').then((module) => module.SettingsPage),
    title: 'Threadkeep · Settings',
  },
  {
    path: 'more',
    canActivate: [ownerGuard],
    loadComponent: () => import('./home/more').then((module) => module.More),
    title: 'Threadkeep · More',
  },
  { path: '**', redirectTo: '' },
];
