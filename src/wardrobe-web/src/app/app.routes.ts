import { Routes } from '@angular/router';
import { Home } from './home/home';
import { Login } from './auth/login';

export const routes: Routes = [
  { path: '', component: Home, title: 'Threadkeep · Welcome' },
  { path: 'login', component: Login, title: 'Threadkeep · Sign in' },
  { path: '**', redirectTo: '' },
];
