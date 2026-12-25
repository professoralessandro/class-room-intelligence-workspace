// QA visual CRI-013: tela de Tipos de Dossie em /app/dossies.
// Login ADMIN -> Dossie -> "Tipos de dossie" -> "Novo tipo de dossie" ->
// preenche nome/codigo/categoria e 2 sessoes com itens livres -> cria ->
// confere o card criado e que o VOCAL continua intacto.
export default async function run(page) {
  const out = {};
  const email = process.env.QA_EMAIL;
  const senha = process.env.QA_SENHA;

  await page.waitForSelector('input[type=email], input[name=email], #email', { timeout: 20000 });
  await page.fill('input[type=email], input[name=email], #email', email);
  await page.fill('input[type=password], #senha', senha);
  await page.click('button[type=submit]');
  await page.waitForURL(/\/app\//, { timeout: 20000 }).catch(() => {});
  await page.waitForTimeout(500);

  await page.locator('nav a', { hasText: /^\s*Dossie\s*$/ }).first().click();
  await page.waitForSelector('h1', { timeout: 15000 });
  await page.waitForTimeout(400);

  // botao de tipos no cabecalho (ADMIN/PROFESSOR)
  const btnTipos = page.getByRole('button', { name: /Tipos de dossie/i });
  out.temBotaoTipos = (await btnTipos.count()) > 0;
  if (!out.temBotaoTipos) return out;
  await btnTipos.click();
  await page.waitForSelector('h1', { timeout: 15000 });
  await page.waitForTimeout(400);
  out.tituloTipos = (await page.locator('h1').first().innerText()).trim();
  out.qtdTiposAntes = await page.locator('.tipo-card').count();

  // novo tipo
  await page.getByRole('button', { name: /Novo tipo de dossie/i }).click();
  await page.waitForSelector('.drawer', { timeout: 10000 });
  await page.waitForTimeout(300);

  const sufixo = String(Date.now()).slice(-6);
  const nomeTipo = `Dossie de teclado QA ${sufixo}`;
  const drawer = page.locator('.drawer');

  await drawer.locator('input[placeholder*="Dossie de teclado"]').fill(nomeTipo);
  // categoria via select (Canto/Teclado...): escolhe "Outra" e digita Teclado
  const selCat = drawer.locator('select').first();
  const opcoesCat = await selCat.locator('option').allInnerTexts();
  out.categoriasDisponiveis = opcoesCat.filter((t) => t && t !== 'Selecione...' && t !== 'Outra (digitar)...').slice(0, 8);
  await selCat.selectOption({ label: 'Outra (digitar)...' });
  await page.waitForTimeout(150);
  await drawer.locator('input[aria-label="Outra categoria de curso"]').fill('Teclado');
  await drawer.locator('input[placeholder*="Ficha de acompanhamento"]').fill('Ficha de acompanhamento de teclado');

  // Sessao 1 (ja existe uma sessao vazia): nome + item
  const secao1 = drawer.locator('.secao-bloco').nth(0);
  await secao1.locator('input[placeholder*="Identificacao"]').fill('1. Quem toca');
  await secao1.locator('input[placeholder*="Independencia"]').fill('Nome artistico');
  await secao1.locator('input[placeholder*="autocomplete"]').first().fill('Teclas, Piano, Sintetizador');

  // Adiciona sessao 2
  await drawer.getByRole('button', { name: /Adicionar sessao/i }).click();
  await page.waitForTimeout(200);
  const secao2 = drawer.locator('.secao-bloco').nth(1);
  await secao2.locator('input[placeholder*="Identificacao"]').fill('2. Evolucao tecnica');
  await secao2.locator('select').selectOption('ESCALA');
  await secao2.locator('input[placeholder*="Independencia"]').fill('Independencia das maos');
  // segundo item na sessao 2
  await secao2.getByRole('button', { name: /Adicionar item/i }).click();
  await page.waitForTimeout(150);
  await secao2.locator('input[placeholder*="Independencia"]').nth(1).fill('Ritmo e pulsacao');

  out.qtdSecoesNoConstrutor = await drawer.locator('.secao-bloco').count();
  await drawer.getByRole('button', { name: /Criar tipo de dossie/i }).click();
  await page.waitForTimeout(1500);

  out.aviso = await page.locator('.alert-ok').innerText().catch(() => '');
  out.drawerFechou = (await page.locator('.drawer').count()) === 0;

  // card criado aparece na lista; VOCAL continua
  const cards = await page.locator('.tipo-card').allInnerTexts();
  out.qtdTiposDepois = cards.length;
  out.cardCriado = cards.find((t) => t.includes(nomeTipo))?.replace(/\s+/g, ' ').slice(0, 200) ?? null;
  out.vocalContinua = cards.some((t) => /Tipo base/i.test(t) && /VOCAL/.test(t));
  out.vocalTemFormulario = (cards.find((t) => /Tipo base/i.test(t)) ?? '').replace(/\s+/g, ' ').slice(0, 200);

  return out;
}
