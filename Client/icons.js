const currency = new Intl.NumberFormat('ru-RU',{useGrouping:true,maximumFractionDigits:0});
export const rubles = value => currency.format(value ?? 0)+' ₽';
export const paths={
  bag:'M9 5V4q0-2 2-2h2q2 0 2 2v1M5 11a6 6 0 0 1 6-6h2a6 6 0 0 1 6 6v9q0 2-2 2H7q-2 0-2-2zM5 13h14M9 16v2M5 12H2v7h3m14-7h3v7h-3M10 9h4',
  health:'M12 21 3.8 12.8C-1 7.7 5.3-.9 12 6c6.7-6.9 13 1.7 8.2 6.8zM5 12h4l2-3 2 6 2-3h4',
  urgent:'M2 8l10-5 10 5v10l-10 4-10-4zM2 8l10 4 10-4m-10 4v10M7 5.5l10 4.5M7 13v2.5m0 2v.1',
  supply:'M4 5h4v14H4zM10 5h4v14h-4zM16 5h4v14h-4zM4 15h4m2 0h4m2 0h4',
  rig:'M3 7l9-5 9 5v10l-9 5-9-5zM3 7l9 5 9-5m-9 5v10M7.5 4.5l9 5v5',
  nodes:'M3 3h6v6H3zM15 15h6v6h-6zM9 6h9v9M5 18h5M7.5 15.5v5',
  back:'M21 12H3m7-7l-7 7 7 7',
  lock:'M5 11h14v10H5zM8 11V7a4 4 0 0 1 8 0v4M12 15v2',
  bench:'M4 20v-6h16v6M2 14h20M6 14V8h12v6M9 8V4h6v4M8 17h3',
  map:'M2 5l6-2 8 3 6-2v15l-6 2-8-3-6 2zM8 3v15M16 6v15',
  skills:'M12 9V3m-6 9v-2h12v2M3 13h6v6H3zm12 0h6v6h-6zM9 3h6v4H9z',
  crew:'M2 20v-2c0-3 3-5 7-5s7 2 7 5v2M12.5 7.5a3.5 3.5 0 1 1-7 0 3.5 3.5 0 1 1 7 0M16 4a3.5 3.5 0 0 1 0 7m2 3q4 1 4 6',
  plus:'M12 5v14M5 12h14',minus:'M5 12h14',down:'M6 9l6 6 6-6',up:'M6 15l6-6 6 6',
  check:'M4 12l5 5L20 6', close:'M5 5l14 14M5 19L19 5',
  save:'M4 3h13l4 4v14H3V3zM7 3v7h9V3M7 21v-7h10v7',
  plans:'M5 5h16v15H5a3 3 0 0 1 0-6h1V2H5a3 3 0 0 0-3 3v12M10 15l7-7m-6 1h2m2 6h2',
  undo:'M9 4L3 10l6 6M4 10h10q7 0 7 6t-7 5',
  view:'M3 8V3h5m8 0h5v5M3 16v5h5m8 0h5v-5M8 12a4 4 0 1 1 8 0 4 4 0 1 1-8 0',
  help:'M2 12a10 10 0 1 1 20 0 10 10 0 1 1-20 0M9 9a3 3 0 1 1 5 2l-2 2v1m0 3v.2',
  sound:'M3 9h4l5-5v16l-5-5H3zM16 8q4 4 0 8m3-11q6 7 0 14',
  muted:'M3 9h4l5-5v16l-5-5H3zM16 9l6 6m-6 0l6-6',
  base:'M3 21V9l9-6 9 6v12H3zm5 0V11h8v10m-8-6h8',
  alloy:'M3 10L8 4h13l-2 9-6 7H2zM3 10h12l6-6M15 10l-2 10',
  target:'M4 12a8 8 0 1 1 16 0 8 8 0 1 1-16 0M12 1v6m0 10v6M1 12h6m10 0h6M11 12h2',
  orbit:'M2 12c0-7 20-7 20 0 0 6-12 6-16 4m3-3l-4 3 3 4',
  drag:'M12 2v20M2 12h20M9 5l3-3 3 3M5 9l-3 3 3 3M19 9l3 3-3 3M9 19l3 3 3-3',
  zoom:'M6 9a6 6 0 0 1 12 0v6a6 6 0 0 1-12 0zM12 7v4',
  rotate:'M19 3v6h-6m6 0a8 8 0 1 0 1 6', trash:'M3 6h18M6 6l1 15h10l1-15M9 5V3h6v2M10 10v7m4-7v7',
  arrow:'M3 12h18m-7-7l7 7-7 7', spark:'M14 2L5 14h6l-1 8 9-12h-6z',
  shield:'M12 2l8 3v6q0 7-8 11-8-4-8-11V5z', log:'M4 4h16v16H4zM8 9h8M8 13h8M8 17h4'
};
export const icon = key => '<svg class="svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+paths[key]+'"/></svg>';
export const escapeText = text => String(text).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
export const $=id=>document.getElementById(id);
