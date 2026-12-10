# 0006 · Distribuição por carregador e publicação no servidor

Data: 2026-12-10 · Situação: aceita (falta definir a pasta de publicação com o TI)

## Contexto

O Syncro precisa chegar a todas as máquinas e ser fácil de atualizar. O código deve ir para o GitHub; até lá fica no servidor. Nada do Syncro deve ficar na Biblioteca. O TI instala nas máquinas; atualização não pode depender de visitar cada uma.

Apontar o `.addin` direto para a rede não serve: o Revit trava a DLL aberta (não dá para atualizar com alguém usando), sem rede o Syncro não abre e o .NET 4.8 restringe assembly vindo da rede.

## Decisão

- **Carregador** (`src/Syncro.Carregador`, net48 e net8): única DLL instalada. Lê `versoes\atual.json` da pasta de publicação, copia a versão para `%LocalAppData%\Cadari\Syncro\versoes\<versão>\<alvo>\` (pasta provisória + troca de nome, marcador `.completo`) e carrega a cópia. Sem rede, usa a última local. No net8 carrega no mesmo `AssemblyLoadContext` do carregador, com as dependências resolvidas da pasta da versão (mesmo padrão de isolamento da DiRoots, contexto 5.4).
- **Publicador** (`src/Syncro.Publicador`): publica a versão (gravando `atual.json` por último), volta versão, mostra a situação e gera a lista da equipe cifrada. Scripts `scripts\publicar.bat` e `scripts\publicar-equipe.bat`.
- **Instalação**: `Instalar Syncro.bat` gerado no `instalador\` da publicação, rodado pelo TI uma vez por máquina (sem administrador).
- **Configuração da empresa**: `config\config.padrao.json` da publicação completa o `config.json` de cada pessoa.
- **Equipe**: fontes só na pasta do TI (`nomes_equipe.csv` + `nomes_completos_syncro.csv`); na publicação vai só `dados\equipe.dat`, cifrado por pessoa com chave derivada do e-mail.

## Consequências

- Atualizar = publicar. Voltar = editar `atual.json` (comando `voltar`).
- A pasta de publicação precisa de escrita restrita: quem escreve nela roda código no Revit de todos.
- O Revit pergunta uma vez sobre o carregador não assinado; assinatura digital (Fase 2) remove a pergunta.
- Revit 2026 isola add-ins: os botões apontam para a cópia local, carregada no contexto do carregador. **Conferir no 2026** que o botão encontra o assembly já carregado (sem segunda cópia).
- Quando o código for para o GitHub, o mesmo `publicar.bat` pode rodar num pipeline (build + publicação), sem mudar a estrutura.
