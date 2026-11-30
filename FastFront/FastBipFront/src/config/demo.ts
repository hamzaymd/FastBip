/**
 * The demo image is built with VITE_DEMO_MODE=true. Screens that would expose
 * workspace administration (and the seeded credentials hint) are hidden there so
 * a portfolio visitor sees the product, not the setup.
 */
export const DEMO_MODE = import.meta.env.VITE_DEMO_MODE === 'true'
