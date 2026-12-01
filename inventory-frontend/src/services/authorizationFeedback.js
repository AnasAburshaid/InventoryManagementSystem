export const authorizationEvent = 'inventory:authorization';
export const forbiddenMessage = 'You are not authorized to perform this action with your current role.';
export const expiredMessage = 'Your session has expired. Sign in again to continue.';

export function authorizationFailure(status, token, refresh = true) {
    window.dispatchEvent(new CustomEvent(authorizationEvent, { detail: { status, token, refresh } }));
    const message = status === 401 ? expiredMessage : forbiddenMessage;
    const error = new Error(message);
    error.response = { status, data: { message } };
    return error;
}
