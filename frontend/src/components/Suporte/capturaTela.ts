const coresModernas = /(?<![\w-])(?:color|oklch|oklab|lch|lab)\([^()]*\)/gi;

const propriedadesDeCor = [
  'color', 'background-color', 'background-image', 'border-top-color', 'border-right-color',
  'border-bottom-color', 'border-left-color', 'box-shadow', 'text-shadow', 'text-decoration-color',
  '-webkit-text-stroke-color',
];

function converterCoresDoClone(clone: Document) {
  const janela = clone.defaultView;
  if (!janela) return;

  const pixel = clone.createElement('canvas');
  pixel.width = pixel.height = 1;
  const contexto = pixel.getContext('2d', { willReadFrequently: true });
  if (!contexto) return;

  const cache = new Map<string, string>();
  const converter = (cor: string) => {
    const existente = cache.get(cor);
    if (existente) return existente;

    contexto.clearRect(0, 0, 1, 1);
    contexto.fillStyle = cor;
    contexto.fillRect(0, 0, 1, 1);
    const [r, g, b, a] = contexto.getImageData(0, 0, 1, 1).data;
    const valor = `rgba(${r}, ${g}, ${b}, ${a / 255})`;
    cache.set(cor, valor);
    return valor;
  };

  // O compositor do html2canvas usa RGB. As cores do Tailwind continuam intactas na página original.
  for (const elemento of clone.querySelectorAll<HTMLElement>('*')) {
    if (!elemento.style) continue;
    const estilos = janela.getComputedStyle(elemento);
    if (estilos.display === 'none') continue;
    for (const propriedade of propriedadesDeCor) {
      const original = estilos.getPropertyValue(propriedade);
      const convertido = original.replace(coresModernas, converter);
      if (convertido !== original) elemento.style.setProperty(propriedade, convertido, 'important');
    }
  }
}

function nomeDaCaptura(data: Date) {
  const doisDigitos = (valor: number) => String(valor).padStart(2, '0');
  return `captura-${data.getFullYear()}-${doisDigitos(data.getMonth() + 1)}-${doisDigitos(data.getDate())}-${doisDigitos(data.getHours())}${doisDigitos(data.getMinutes())}.png`;
}

export async function capturarTela(): Promise<File> {
  const { default: html2canvas } = await import('html2canvas');
  const pagina = document.documentElement;
  const recursos: { iframe?: Element } = {};

  try {
    const canvas = await html2canvas(pagina, {
      x: window.scrollX,
      y: window.scrollY,
      width: pagina.clientWidth,
      height: pagina.clientHeight,
      scale: 1,
      useCORS: true,
      logging: false,
      imageTimeout: 5_000,
      onclone: (clone) => {
        recursos.iframe = clone.defaultView?.frameElement ?? undefined;
        converterCoresDoClone(clone);
      },
    });

    const png = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'));
    if (!png?.size) throw new Error('A captura não gerou uma imagem.');
    return new File([png], nomeDaCaptura(new Date()), { type: 'image/png' });
  } finally {
    recursos.iframe?.remove();
  }
}
