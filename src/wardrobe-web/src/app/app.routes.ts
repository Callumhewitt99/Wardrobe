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
    path: 'wardrobe/:id',
    canActivate: [ownerGuard],
    canDeactivate: [unsavedGuard],
    loadComponent: () => import('./wardrobe/item-page').then((module) => module.ItemPage),
    title: 'Threadkeep · Clothing detail',
  },
  {
    path: 'more',
    canActivate: [ownerGuard],
    loadComponent: () => import('./home/more').then((module) => module.More),
    title: 'Threadkeep · More',
  },
  { path: '**', redirectTo: '' },
];
