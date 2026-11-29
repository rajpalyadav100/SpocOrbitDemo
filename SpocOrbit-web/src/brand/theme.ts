import { brand } from './brand';
import { derivePalette } from './palette';

/** The resolved default palette, handy for inline styles and charts. */
export const theme = derivePalette(brand.colours.cyan, brand.colours.navy);
