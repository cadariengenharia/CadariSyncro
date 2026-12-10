# 0003. Login, temas das janelas e ferramentas de parâmetros e folhas

**Data:** 2026-11-11
**Situação:** aceita

## Contexto

Pedidos para a v0.2.0:

1. O Syncro só funciona com usuário conectado. Quem não tem conta cria uma com o e-mail, e o e-mail precisa estar na base de e-mails cadastrados da Cadari. Ainda não precisa ser o sistema definitivo.
2. Janelas na identidade visual da Cadari, mais minimalistas (sem listras com check nos títulos), com três temas como a tela de carregamento: claro, escuro e azul.
3. A animação de carregamento (`Syncro · Identidade visual/Carregamento`) no login e onde fizer sentido.
4. Exportar folhas de vários projetos abertos de uma vez.
5. Funcionalidades equivalentes às do ParaManager, OneParameter, SheetLink, TableGen, ViewManager e SheetGen (DiRoots).

## Decisão

### Login

- Regras em `Syncro.Nucleo.Usuarios` (sem interface, testadas): `ServicoAutenticacao`, `RepositorioUsuarios`, `BaseEmailsCadari`, `ArquivoSessao`.
- Senha guardada só como hash PBKDF2 com sal (100 mil iterações). Nunca em texto.
- **Base de e-mails:** arquivo texto com um e-mail por linha, caminho em `ArquivoEmailsCadari`. Enquanto o arquivo não existir (modo provisório), qualquer e-mail `@cadariengenharia.com.br` pode criar conta.
- **Contas:** arquivo JSON em `ArquivoUsuarios` (padrão: `%AppData%\Cadari\Syncro\usuarios.json`, ou seja, por máquina). Para valer em todas as máquinas, apontar para uma pasta da rede definida com o TI.
- "Manter conectado" salva a sessão por 30 dias em `%AppData%\Cadari\Syncro\sessao.json`.
- `ComandoSyncro` exige login antes de qualquer ferramenta e grava o e-mail no log (`UsuarioSyncro`).
- **Provisório:** é uma barreira de identificação, não de segurança. A versão definitiva deve autenticar contra a base do TI (Active Directory/Microsoft 365 ou serviço próprio). Só `ServicoAutenticacao` muda.

### Temas e janelas

- Caminho B do manual (seção 17.0): identidade Cadari com o acabamento do Vizzo. Superfícies limpas, raio 8 nos controles, títulos de seção em caixa alta pequena, sem listras.
- Três temas em `Interface/Tema/Paleta.cs`, com os tokens do manual: **Claro** (Vizzo claro, botão azul Cadari), **Escuro** (preto puro do Vizzo, igual ao "escuro" da tela de carregamento) e **Azul** (fundo `#10475C`, botão dourado, igual ao "azul" da tela de carregamento).
- Toda janela herda de `JanelaSyncro`: barra de título própria com o símbolo, o título, três bolinhas de tema e minimizar/maximizar/fechar. A escolha fica salva por pessoa (`Tema` no config.json).
- Fonte: Inter, com Segoe UI de reserva (a Inter não vem com o Windows).

### Carregamento

- `MarcaCarregando` reproduz o HTML: arco azul (ou branco nos temas escuros) e arco dourado girando no próprio centro, 1,7 s de giro + 0,2 s parado, no efeito **Simples** do HTML (o gradativo foi descartado em 2026-11-11; ainda existe em `MarcaCarregando.Gradativo`, desligado).
- Aparece no login e na `TelaCarregamento`, que roda numa thread própria para continuar animada enquanto o Revit exporta ou lê o modelo.

### Vários projetos

- A exportação lista os projetos abertos (sem famílias e vínculos). Com mais de um, aparece o quadro "Projetos abertos" e a coluna Projeto. O PDF combinado é um por projeto, porque a API do Revit não junta documentos diferentes num só PDF.

### Ferramentas novas (nomes próprios, implementação própria com a Revit API)

| Referência DiRoots | Ferramenta Syncro | Painel |
|---|---|---|
| ParaManager | Gerenciar parâmetros | Dados |
| OneParameter | Editar valores | Dados |
| SheetLink | Planilha de dados | Dados |
| TableGen | Tabela do Excel | Documentação |
| ViewManager | Gerenciar vistas | Documentação |
| SheetGen | Criar folhas | Documentação |

- O código da DiRoots não foi descompilado nem copiado (produto comercial, licença proíbe). Os produtos servem só de referência de funcionalidade.
- Excel lido e escrito por `Nucleo/Planilhas/PlanilhaXlsx` (zip + XML, sem biblioteca externa), para não brigar com DLLs de outros add-ins carregados no Revit.

## Consequências

- Primeiro uso em cada máquina pede login. Contas criadas numa máquina não existem em outra até `ArquivoUsuarios` apontar para a rede.
- Janelas novas precisam herdar de `JanelaSyncro` e usar só `DynamicResource` com as chaves da paleta.
- Ferramentas Python e Dynamo continuam para a Fase 3 (decisão 0001).
