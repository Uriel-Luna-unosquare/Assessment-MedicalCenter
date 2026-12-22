import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';

export const XsrfInterceptor: HttpInterceptorFn = (req, next) => {
  const token = getCookie('MedicalCenter.XSRF');
  if (token && (req.method === 'POST' || req.method === 'DELETE' || req.method === 'PUT')) {
    req = req.clone({ setHeaders: { 'X-XSRF-TOKEN': token } });
  }
  return next(req);
};

function getCookie(name: string): string | null {
  const value = `; ${document.cookie}`;
  const parts = value.split(`; ${name}=`);
  if (parts.length === 2) return parts.pop()!.split(';').shift()! || null;
  return null;
}
