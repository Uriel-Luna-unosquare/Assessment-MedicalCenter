import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, mergeMap, throwError } from 'rxjs';
import { CsrfService } from '../services/csrf.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const csrf = inject(CsrfService);

  const handleError = (err: unknown) => {
    if ((err as { status?: number })?.status === 401) {
      router.navigate(['/login']);
    }
    return throwError(() => err);
  };

  if (['POST', 'PUT', 'PATCH', 'DELETE'].includes(req.method)) {
    return csrf.getToken().pipe(
      mergeMap(token => next(req.clone({ setHeaders: { 'X-CSRF-TOKEN': token } }))),
      catchError(handleError)
    );
  }

  return next(req).pipe(catchError(handleError));
};