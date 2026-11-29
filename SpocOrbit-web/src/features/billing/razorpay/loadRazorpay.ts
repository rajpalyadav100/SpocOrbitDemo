const SCRIPT_URL = 'https://checkout.razorpay.com/v1/checkout.js';

let loading: Promise<void> | null = null;

/** FE-BILL-002: loads Razorpay's official checkout.js once, on first use. A failed load can be retried. */
export function loadRazorpay(): Promise<void> {
  if (window.Razorpay) return Promise.resolve();
  loading ??= new Promise<void>((resolve, reject) => {
    const s = document.createElement('script');
    s.src = SCRIPT_URL;
    s.async = true;
    s.onload = () => resolve();
    s.onerror = () => {
      loading = null;
      s.remove();
      reject(new Error('RAZORPAY_SCRIPT_FAILED'));
    };
    document.body.appendChild(s);
  });
  return loading;
}
