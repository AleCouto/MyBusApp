# Publicação para teste real

Este documento define a proposta e os requisitos da publicação do MyBusApp.
O [`roadmap.md`](roadmap.md) continua a ser o único plano ativo e define a
ordem e o estado das tarefas.

## Objetivo e proposta

Publicar a versão atual para testes reais com objetivo de custo zero, mantendo
o repositório existente e sem usar Cloudflare:

- GitHub Pages aloja a aplicação Blazor WebAssembly e os dados estáticos GTFS.
- GitHub Actions compila, testa, prepara e publica os artefactos.
- A aplicação continua sem backend e consome JSON estático gerado offline.
- Os dados da aplicação e dos feeds são servidos no mesmo site.

Esta é uma proposta, não uma confirmação de custo zero. Antes de escolher a
configuração final, confirmar a visibilidade do repositório, o plano da conta,
as condições atuais do GitHub Pages e os limites de execução, armazenamento e
tráfego aplicáveis. A publicação não deve expor credenciais ou segredos:
qualquer conteúdo enviado ao browser é público.

Estado em 2026-12-08: a aplicação está publicada no GitHub Pages e foi
verificada manualmente pelo utilizador. O workflow
[`.github/workflows/pages.yml`](../.github/workflows/pages.yml) publica em
push para `main` e manualmente; atualiza os quatro feeds estáticos (CP, Carris
Lisboa, Fertagus e Metro) duas vezes por dia ou quando a execução manual mantém
`refresh_gtfs` selecionado. A execução agendada ocorre todos os dias às 04:17
e 16:17 UTC. Os quatro ZIPs, manifestos e ficheiros referenciados
são validados antes de integrar os JSON no artefacto. A licença do Metro é
verificada automaticamente nos metadados. A inclusão de CP e Carris v2.11
baseia-se na confirmação do utilizador, em 2026-12-08, de que as respetivas
condições de redistribuição estão resolvidas; Fertagus mantém a licença CC BY
4.0 confirmada no registo NAP 185, mas o workflow já não verifica esse
metadado. Se não houver alterações numa execução agendada, não há novo
deployment. Pushes publicam a aplicação e os dados versionados sem voltar a
descarregar os feeds.

Verificação inicial em 2026-12-02: o repositório é público; os runners GitHub-hosted
padrão são gratuitos para repositórios públicos. A documentação do Pages
define o máximo publicado de 1 GB, timeout de 10 minutos e limite indicativo
de tráfego de 100 GB/mês. O publish local sem ficheiros comprimidos tem cerca
de 332 MB, abaixo do máximo; o tráfego real continua desconhecido. Não há
confirmação independente dos custos ou do tráfego efetivo da conta.
Fontes: [limites do GitHub Pages](https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits),
[faturação do GitHub Actions](https://docs.github.com/en/billing/concepts/product-billing/github-actions)
e [configuração da origem Pages](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site).

## Fase 1 — Auditoria não destrutiva

É a primeira atividade. Durante esta fase, não alterar nem apagar código,
configuração, dados ou workflows; não mover, renomear ou regenerar ficheiros.
Preservar todas as alterações existentes no working tree e não executar
operações Git destrutivas.

Inventariar, com evidências:

1. Estrutura do repositório, configuração Git e dependências de caminhos locais.
2. Ficheiros GTFS consumidos pelos serviços e os seus caminhos de manifesto.
3. Funcionamento do `Tools/GtfsDataGenerator`, incluindo substituição ou
   acumulação de ficheiros entre gerações.
4. Tamanhos dos dados, da aplicação e do histórico Git; separar dados usados,
   temporários, extrações e artefactos de desenvolvimento.
5. Tamanho estimado do artefacto publicado, sem incluir `bin`, `obj` ou
   temporários.
6. Compatibilidade dos caminhos e recursos estáticos com o subcaminho
   `/MyBusApp/` do GitHub Pages.
7. Credenciais ou conteúdo que não deve ser exposto numa aplicação pública.
8. Visibilidade do repositório e requisitos de custo e limites, confirmados
   nas fontes oficiais atuais.

O relatório deve apresentar o inventário, os riscos, as alterações necessárias
por fase e as decisões que dependem do utilizador. Depois de o apresentar,
aguardar aprovação antes de iniciar qualquer implementação.

## Fase 2 — Geração segura dos dados

Após aprovação da auditoria, tornar a geração repetível e segura:

1. Obter cada feed e gerar os dados numa pasta temporária.
2. dados atualizados 
3. Validar o ZIP, o schema, o manifesto e todas as referências.
4. Comparar a geração validada com os dados atuais e evitar publicações sem
   alterações.
5. Preparar a atualização apenas depois de a geração estar completa e válida.
6. Manter a última versão publicada intacta se obtenção, geração ou validação
   falhar.
7. Isolar atualizações por operador e manter ficheiros intermédios fora do
   artefacto público.
8. Registar o resultado por operador.

Reutilizar o generator existente. Decidir, com base nos tamanhos e tempos
medidos, se os JSON gerados ficam no histórico Git ou são acrescentados apenas
ao artefacto de publicação do workflow.

## Fase 3 — Publicação inicial

Após aprovação da auditoria e da estratégia de dados, preparar GitHub Actions
para:

- Restaurar dependências, compilar em `Release` com .NET 10 e executar testes.
- Reescrever o `base href` apenas no artefacto publicado para
  `/MyBusApp/`, preservando `/` para desenvolvimento local.
- Configurar fallback para navegação e refresh das rotas Blazor.
- Incluir `.nojekyll` na raiz do artefacto para que `_framework/` não seja
  omitido pelo processamento padrão do Pages.
- Mostrar atribuição visível para cada feed distribuído sob CC BY 4.0,
  incluindo ligação à fonte e à licença e indicação de que os dados foram
  adaptados.
- Implementar o fallback de SPA com `404.html` e o script correspondente no
  `index.html`; validar acesso direto e refresh de rotas.
- Confirmar a integridade dos ficheiros JavaScript no artefacto. A regra
  `.gitattributes` `*.js binary` é relevante se esses assets forem
  versionados/processados pelo Git; não assumir que é necessária para assets
  gerados apenas durante o workflow.
- Evitar recursos Brotli/Gzip no artefacto: no `Release`, desativar a
  compressão do Blazor e dos Static Web Assets. Um publish local limpo
  confirmou zero ficheiros `.br`/`.gz`; assim não é necessário um decoder.
- Gerar os JavaScript durante o workflow e carregá-los diretamente no
  artefacto Pages, sem os versionar ou processar como texto pelo Git. Validar
  a integridade no browser após o deployment.
- Incluir os dados GTFS validados nos caminhos esperados pela aplicação.
- Publicar aplicação e dados como um único artefacto no GitHub Pages.

Seguir o [guia oficial da Microsoft para Blazor WebAssembly no GitHub
Pages](https://learn.microsoft.com/en-us/aspnet/core/blazor/host-and-deploy/webassembly/github-pages?view=aspnetcore-10.0)
e confirmar os passos com a documentação do GitHub aplicável. Os nomes de
ficheiros e caminhos ilustrativos do plano recebido não substituem a auditoria
dos caminhos reais do projeto.

## Fase 4 — Validação da publicação

Validar no endereço público:

- A aplicação abre e as rotas funcionam por navegação e refresh direto.
- Os dados GTFS e manifestos são carregados pelos caminhos publicados.
- Os dados publicados correspondem a uma geração completa e validada.
- Erros de um feed não removem a última versão válida nem afetam outros
  operadores.
- Testes automatizados passam; a aplicação é verificada manualmente em desktop
  e mobile e sem erros relevantes na consola.
- Tamanho, tráfego e execução permanecem dentro das condições gratuitas
  confirmadas na Fase 1.

## Fase 5 — Atualizações automatizadas

O workflow tem duas execuções diárias (04:17 e 16:17 UTC) e uma execução
manual para os quatro feeds estáticos
suportados: CP, Carris Lisboa, Fertagus e Metro de Lisboa. Cada ZIP é
descarregado e validado antes de chamar o generator; o manifesto e cada ficheiro
referenciado também são verificados. Uma falha termina a execução sem
substituir o deployment atual. As execuções agendadas só publicam se pelo menos
um hash de feed mudar. O resumo identifica os feeds atualizados ou inalterados.
Os metadados de licença do Metro são verificados automaticamente. A inclusão
de CP e Carris v2.11 decorre da confirmação do utilizador em 2026-12-08; a
licença CC BY 4.0 da Fertagus está confirmada no registo NAP 185, mas não é
verificada pelo workflow. Antes de acrescentar outras fontes, confirmar a URL
oficial, o formato e as condições de redistribuição da versão do feed.

## Fase 6 — Manutenção e recuperação

Documentar como executar e diagnosticar os workflows, verificar uma geração,
recuperar a última versão válida e voltar a publicar a aplicação e os dados.

## Condições de conclusão

A publicação só fica concluída quando todos os critérios da Fase 4 passam,
o custo zero foi confirmado para a conta e visibilidade escolhidas e existe
documentação de manutenção e recuperação. Os limites citados no plano recebido
— site de 1 GB, tráfego de 100 GB por mês e publicação com timeout de 10
minutos — são valores a confirmar nas políticas oficiais atuais, não garantias
deste documento.
