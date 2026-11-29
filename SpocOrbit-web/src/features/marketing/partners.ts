import { LEGACY_NAMED_PARTNER } from '../../compat/legacyBrand';

/**
 * FE-ABOUT-001: approved partner logos, in the reference order. Shared by the homepage "Trusted by" strip
 * (FE-HOME-001) and the About page so the list, file paths and sizes live in one place.
 * Files are supplied by the business (see DG-HOME-001-NOTES.md); adjust width/height to each file's real ratio.
 */
export interface Partner {
  name: string;
  logo: string;
  width: number;
  height: number;
}

export const PARTNERS: Partner[] = [
  { name: 'Koenig Solutions', logo: '/marketing/partners/koenig.png', width: 82, height: 31 },
  { name: 'RoadMech', logo: '/marketing/partners/roadmech.png', width: 127, height: 27 },
  { name: 'SkillUpWork', logo: '/marketing/partners/skillupwork.png', width: 129, height: 32 },
  { name: 'CareNexus', logo: '/marketing/partners/carenexus.png', width: 127, height: 32 },
  { name: LEGACY_NAMED_PARTNER.name, logo: LEGACY_NAMED_PARTNER.logo, width: 123, height: 32 },
];
