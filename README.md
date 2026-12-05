<p align="center">
  <img src="https://repo.ashfall-codex.dev/img/masterevent.png" alt="MasterEvent" width="128" />
</p>

<h1 align="center">MasterEvent</h1>

<p align="center">
  <b>Assistant pour FFXIV</b> : Outil pour les Maîtres du Jeu et les joueurs en roleplay, permettant de gérer des marqueurs de terrain, jets de dés, initiative, fiches de personnages, météo et bien plus, avec synchronisation en temps réel.
</p>

<p align="center">
<a href="https://argus.arediss.fr"><img src="https://argus.arediss.fr/api/public/badges/963dafc8-ea9d-430c-99d0-bd9832fb5ba1/badge.svg" alt="Contrôle qualité" /></a>
<a href="https://argus.arediss.fr"><img src="https://argus.arediss.fr/api/public/badges/963dafc8-ea9d-430c-99d0-bd9832fb5ba1/badge.svg?metric=reliability" alt="Fiabilité" /></a>
<a href="https://argus.arediss.fr"><img src="https://argus.arediss.fr/api/public/badges/963dafc8-ea9d-430c-99d0-bd9832fb5ba1/badge.svg?metric=security" alt="Sécurité" /></a>
<a href="https://argus.arediss.fr"><img src="https://argus.arediss.fr/api/public/badges/963dafc8-ea9d-430c-99d0-bd9832fb5ba1/badge.svg?metric=maintainability" alt="Maintenabilité" /></a>
<a href="https://argus.arediss.fr"><img src="https://argus.arediss.fr/api/public/badges/963dafc8-ea9d-430c-99d0-bd9832fb5ba1/badge.svg?metric=vulnerabilities" alt="Vulnérabilités" /></a>
</p>

<p align="center">
<a href="https://github.com/Ashfall-Codex/MasterEvent/actions/workflows/build.yml"><img src="https://github.com/Ashfall-Codex/MasterEvent/actions/workflows/build.yml/badge.svg" alt="Compilation du plugin" /></a>
<a href="https://github.com/Ashfall-Codex/MasterEventRelay/actions/workflows/prod.yml"><img src="https://github.com/Ashfall-Codex/MasterEventRelay/actions/workflows/prod.yml/badge.svg" alt="Déploiement du relais" /></a>
<a href="https://github.com/Ashfall-Codex/MasterEvent/blob/master/LICENSE"><img src="https://img.shields.io/badge/Licence-GPL--v3-blue.svg" alt="Licence : GPL-v3" /></a>
<a href="https://github.com/Ashfall-Codex/MasterEvent/releases"><img src="https://img.shields.io/github/v/release/Ashfall-Codex/MasterEvent?include_prereleases" alt="Dernière version" /></a>
<a href="https://github.com/Ashfall-Codex/MasterEvent/blob/master/AI-DECLARATION.md"><img src="https://img.shields.io/badge/ai_declaration-assist-fef9c3" alt="AI-DECLARATION : assist" /></a>
</p>

---

## Fonctionnalités

### Assistant de configuration

- **Setup guidé** au premier lancement.
- **7 étapes** : Bienvenue, RGPD, Modèle, Résultat, Fiche de personnage, Test de dés, Complétion
- **Création de modèle intégrée** avec éditeur complet ou **import par code de partage**
- **Création de fiche** avec pré-remplissage du nom du personnage actuel
- **Test interactif** des dés directement dans l'assistant
- Accessible à tout moment depuis les Réglages > Guide

### Gestion des marqueurs

- **8 marqueurs** (A, B, C, D, 1, 2, 3, 4) entièrement configurables
- **Nom** personnalisé (max 26 caractères)
- **Points de vie** (PV) avec barre visuelle, mode pourcentage ou points
- **Points d'éther** (PE) optionnels avec barre dédiée
- **Bouclier** avec overlay visuel sur la barre de vie
- **Attitude** : Hostile (rouge), Neutre (jaune), Amical (vert)
- **Statut Boss** pour les ennemis importants
- **Compteurs personnalisés** illimités avec couleur RGB configurable
- **Statistiques** configurables par marqueur (MJ uniquement, non visibles par les joueurs)
- **Bonus/malus temporaire** applicable aux marqueurs et joueurs
- **Placement, déplacement et suppression** des waymarks en jeu

### PNJ incarnés

- **Pose de PNJ natifs** dans le monde, **8 simultanés maximum**, sans plugin tiers pour les apparences de base
- **Quatre sources d'apparence** : copie du personnage local, import d'un fichier Anamnesis `.chara`, import d'un fichier `.mcdf`, ou design Glamourer
- **PNJ moddés** : un MCDF apporte ses mods Penumbra, son état Glamourer et son profil Customize+ ; les fichiers transitent par le relais pour que les joueurs voient le même PNJ. Customize+ reste facultatif : sans lui, le PNJ s'affiche sans ses proportions
- **Monstres** : recherche d'un animal ou d'un monstre du jeu par son nom, ou copie de la cible, avec les mêmes barres, statistiques et jets qu'un PNJ
- **Emotes et postures** : catalogue d'emotes issu des données du jeu, maintien de la pose, dégainement des armes, rejeu de l'animation
- **Fiche complète** par PNJ : PV, bouclier, attitude, statut Boss, compteurs personnalisés et statistiques, au même titre qu'un marqueur
- **Alignement sur le modèle actif** : un PNJ posé reçoit les stats et compteurs du modèle ; les PNJ déjà en place se réalignent à chaque activation de modèle, en conservant les valeurs déjà saisies
- **Jets de dés par PNJ**, avec ou sans statistique, bonus/malus temporaire pris en compte
- **Initiative** : les PNJ rejoignent l'ordre de passage avec le modificateur de la stat d'initiative du modèle
- **Presets de PNJ** : apparence, posture et fiche enregistrées sous un nom, pour reposer un personnage récurrent
- **Synchronisation dans la session** : les PNJ du MJ apparaissent chez les joueurs présents dans la même zone et suivent ses déplacements (position, rotation, emote, vitalité)
- **Garde de sécurité** : spawn refusé en donjon matchmaké, en PvP, pendant une cinématique et lors des transitions de zone

### Mode tactique

- **Vue tour par tour** dédiée, en complément du suivi d'initiative
- **Overlay de terrain** : barres de vie flottantes au-dessus des participants, joueurs et PNJ, avec code couleur par nature
- **Caméra tactique** : vue plongeante optionnelle pendant le combat, état initial restauré en sortie
- **Quota de déplacement** : suivi en yalms du déplacement pendant le tour, tracé du chemin au sol, quota défini par modèle ou par statistique de déplacement
- **« Finir mon tour »** : le joueur signale la fin de son tour, ou de celui de son groupe de passage, le MJ reste seul maître de l'ordre de passage
- **Masquage des plaques de nom** pendant le combat (option)
- **Emote de mise à terre** automatique au passage des PV à zéro (option)
- Overlays affichés uniquement en jeu, jamais sur l'écran d'accueil

### Bloc-notes

- **Notes libres de session**, jusqu'à 20 000 caractères, dans une fenêtre dédiée
- **Sauvegarde automatique** deux secondes après la dernière frappe
- Synchronisation vers le coffre Ashfall Connect au même titre que les fiches et les modèles

### Système de dés

- **Multi-dés** : support complet des formules XdY (ex : `2d20`, `5d6`)
- **Animation multi-dés** : N icosaèdres 3D animés côte à côte avec révélation individuelle
- **Vitesse d'animation réglable** : x1, x1.5 ou x2 depuis les paramètres
- **Éditeur de formule** : deux champs « Nombre de dés » et « Nombre de faces » (au lieu d'un champ texte)
- **Jets avec statistiques** : modificateurs de stat appliqués automatiquement
- **Bonus/malus temporaires** pris en compte dans les jets
- **Seuils critiques configurables par modèle** : réussite et échec critique selon un seuil personnalisé, avec deux modes (« plus c'est haut, mieux c'est » ou « plus c'est bas, mieux c'est ») pour couvrir les systèmes de jeu roll-under
- **Breakdown** affiché en chat et historique : `14 + 13 = 27/40 (+5) = 32`
- **Jet demandé par le MJ** : choix de la statistique et du seuil de réussite, le joueur reçoit la demande (toast, chat, avis dans la vue joueur, ou fenêtre au centre de l'écran quand la vue est fermée) et lance ; la table voit tomber le verdict
- **Historique des jets** consultable (20 derniers) avec effacement, verdict affiché à côté du résultat
- Diffusion en temps réel à tous les joueurs connectés
- Rétrocompatible avec les anciens clients (champ `rollDice` nullable)

### Système de modèles (templates)

- Création de modèles d'événement personnalisés
- Configuration par modèle : mode PV/PE, bouclier, barre PE, formule de dé, seuils critiques, stat d'initiative, stat de déplacement, quota de déplacement, compteurs, statistiques
- **Deux modes de résolution des statistiques** : modificateur ajouté au jet, ou seuil à atteindre
- **Partage de modèles** via code court (6 caractères) sur le serveur relais
- Option de stockage **permanent** ou **temporaire** (7 jours) sur le serveur
- **Versioning et abonnements** :
  - Chaque modèle partagé porte un numéro de version qui s'incrémente à chaque mise à jour
  - Les joueurs qui importent un modèle deviennent **abonnés** : le modèle est en lecture seule chez eux (édition et partage désactivés)
  - **Mise à jour automatique** : au démarrage ou via notification temps réel, le plugin compare les versions et télécharge la dernière itération publiée par le créateur
  - **Seul le créateur** peut publier une mise à jour, grâce à un jeton d'autorisation stocké localement (vérification par hash côté serveur)
- **Listing séparé** : « Mes modèles » (créés localement, tous droits) et « Modèles abonnés » (importés, cadenas visuel, boutons limités à Charger / Se désabonner)
- **Synchronisation des fiches liées** : quand un modèle abonné est mis à jour, les `PlayerSheet` qui l'utilisent sont alignées automatiquement (stats et compteurs ajoutés, retirés ou renommés selon les identifiants stables du modèle). Un résumé par fiche est affiché dans le chat.
- **Partage au groupe** : diffusion du modèle actif à tous les joueurs connectés dans la session courante
- Bibliothèque de modèles sauvegardée localement, modèle par défaut configurable

### Système de profils (fiches personnage)

- **Création de profils** liés à un modèle importé ou créé
- Personnalisation des PV, PE, statistiques et compteurs par profil
- **Plusieurs profils** possibles (un par événement / modèle)
- **Adaptation automatique** lors de la mise à jour du modèle parent (cf. plus haut)
- Changement de fiche depuis la carte « Ma fiche » de la **vue joueur** (filtré par le modèle actif du MJ)
- **Fiche par défaut et modèle actif propres à chaque personnage** : au changement de personnage, le plugin recharge les siens et se reconnecte au relais sous la bonne identité
- Sauvegarde locale en JSON

### Fiches de personnage et portraits

- **Fiche en fenêtre séparée** : clic droit sur un membre du groupe, ou bouton dans la liste, pour ouvrir sa fiche sans quitter la vue courante
- **Une fenêtre par joueur**, gardée ouverte le temps de la scène
- **Interopérabilité avec UmbraSync** : quand les deux plugins Ashfall sont installés, la fiche reprend le profil RP et le portrait de la paire, par IPC locale, sans que rien ne transite par le réseau
- **Portraits** repris à cinq endroits : vue joueur, liste des profils, liste du groupe, bandeau tactique et fiche d'un autre joueur
- UmbraSync s'efface du menu contextuel là où MasterEvent présente déjà la fiche, et seulement là

### Notes de version

- **Fenêtre de nouveautés** ouverte automatiquement à la première exécution d'une nouvelle version
- Bouton « J'ai lu » pour valider, ou fermeture simple ; la fenêtre ne revient qu'au changement de version affichée
- Consultable à tout moment depuis Réglages > À propos
- Contenu embarqué dans le plugin, en français et en anglais

### Vue joueur

- **Un seul écran**, sur le modèle de l'onglet Scène du MJ : la barre de séance, puis la scène ou l'ordre du tour à gauche et la carte « Ma fiche » à droite ; en fenêtre étroite, un sélecteur passe de l'un à l'autre
- **Barre de séance** : le lobby et les joueurs en ligne, l'ambiance choisie par le MJ, la manche et la progression en combat, puis les dés et le menu « ... ». Le seul bouton plein dit ce que le MJ attend : « Lancer Dextérité » quand il demande un jet, « Finir mon tour » ou « Finir le tour du groupe » quand c'est son tour
- **Avis** sous la barre : la demande de jet, la reconnexion, et la dernière annonce du MJ, gardée jusqu'à ce qu'on la masque
- **Sur le terrain** : les marqueurs visibles et les PNJ de la scène, avec leur attitude et leurs PV ; un clic sur un marqueur montre ses PE, ses compteurs, son bonus et son dernier jet
- **Joueurs** : les autres joueurs, leur connexion et leurs PV ; un clic ouvre leur fiche
- **Ordre du tour** en combat : initiative, coche de ceux qui ont joué, « Vous » et « À vous » sur sa ligne, groupes de passage ; puis ce qui est sur le terrain hors de l'initiative
- **Ma fiche**, en lecture seule : PV, PE, compteurs, bonus temporaire, déplacement pendant son tour, toutes les stats et le dernier jet avec son verdict ; un clic sur une stat lance le dé
- **Fenêtre Dés** : jet sans stat ou avec une stat, et l'historique des 20 derniers jets
- **États sans séance dits en clair** : hors séance, hors ligne avec « Se reconnecter », demande en attente ou refusée, version trop ancienne, instance en cours
- Accessible via `/masterevent joueur` ou le dé de la barre flottante

### Mode MJ + Joueur

- **Participer en tant que joueur** : le MJ peut cocher cette option pour ouvrir automatiquement la vue joueur en parallèle de la vue MJ
- Permet au MJ de lancer ses propres dés et gérer sa fiche tout en maîtrisant la session

### Suivi des tours / Initiative

- **Lancement de combat** avec jet d'initiative automatique pour tous les marqueurs et joueurs
- **Ajout de participants en cours de combat** via le bouton « + » (marqueurs ou joueurs non encore présents)
- **Ordre de passage** trié par initiative, avec indicateur du tour actif
- **Groupes de passage** : plusieurs participants peuvent être fusionnés dans une même phase de tour et jouer simultanément (« Alice, Bob et Charlie jouent »), avec un libellé personnalisable par groupe et un état « a joué » partagé
- **Actions par entrée** : cocher « a joué », relancer l'initiative, monter/descendre dans l'ordre, fusionner avec un voisin ou détacher, retirer du combat
- **Actions par groupe** : déplacer tout le bloc (montée/descente), renommer, dissoudre
- **Manche suivante** : remet les coches à zéro, décrémente les bonus/malus temporaires, dont la durée se compte en manches
- **Notifications toast** pour annoncer le prochain participant (ou le groupe) et la fin de manche ; le joueur dont c'est le tour reçoit « À vous de jouer ! »
- Synchronisation en temps réel avec tous les joueurs connectés

### Annonce du MJ

- **Message libre** à l'écran (overlay rouge rubis centré) et dans le chat, diffusé à tous les joueurs connectés
- Limité à 180 caractères, wrap automatique multi-lignes, durée d'affichage proportionnelle à la longueur du message (3 à 10 secondes)
- Déclenché depuis la sidebar via un bouton mégaphone dédié (réservé au MJ)

### Second écran

- **La vue MJ dans un navigateur** du même PC, par exemple sur un autre moniteur : joueurs, terrain, ordre du tour, demandes d'accès, jets et notes, mis à jour environ quatre fois par seconde, et aussitôt après une action faite depuis la page
- **Ouverture** depuis le bouton « Second écran » de la sidebar, présent en lobby ; le lien sert une seule fois et expire au bout de 2 minutes, un rechargement de la page garde la session
- **Mener la scène depuis la page** : lancer le combat, finir le tour de celui qui joue et passer à la manche suivante (le bouton plein de la barre), cocher « A joué », ajuster PV, PM et bouclier (- et +, Maj pour 5, ou une valeur saisie dans le détail : `40` fixe, `-12` et `+5` ajoutent), faire un jet pour un marqueur ou un PNJ avec ou sans stat, demander un jet à un joueur (stat et seuil), accepter ou refuser une demande d'accès (refuser demande confirmation) et envoyer une annonce
- **Même effet qu'en jeu** : chaque geste passe par le même code que l'onglet Scène, avec les droits revérifiés au moment d'agir ; les joueurs voient la même chose que si le MJ avait cliqué en jeu. Un double clic ne lance pas deux combats, ne finit pas deux tours et ne saute pas de manche ; sur - et +, chaque clic compte. Un refus s'affiche en clair sur la page (« L'état a changé entre-temps : rien n'a été fait »)
- **Restent en jeu** : terminer le combat, la manche suivante forcée, l'initiative (relancer, regrouper, réordonner, ajouter ou retirer un participant), la promotion, le retrait du lobby, la passation, PV et PM max, compteurs, bonus temporaires, yalms, jet libre, balises, PNJ, météo et heure
- **Lecture seule** tant que le relais n'est pas en séance dans un lobby ; le co-MJ n'y fait que des jets pour ses marqueurs
- **Même PC seulement** : le plugin sert la page sur `127.0.0.1`, la page ne parle qu'au jeu, jamais au relais ni à Ashfall Connect ; le lien donne le droit d'agir sur la scène, et chaque nouvelle page connectée est signalée par une ligne dans le chat du MJ
- **Masquer le privé** retire stats, compteurs, notes, demandes et jets de la page le temps de partager l'écran ; le réglage « Ouvrir avec le privé masqué » de la fenêtre Second écran l'applique à chaque nouvelle page ; **Couper**, en jeu, ferme les pages ouvertes et arrête l'écoute
- Réservé au MJ et aux co-MJ d'un lobby, trois sessions de navigateur au plus ; la page se coupe si le lobby se termine ou si le rôle est perdu

### Gestion du groupe

- **Vue MJ** (Maître du Jeu) pour le chef de groupe
- **Vue Joueur** en lecture seule pour les autres membres
- **Système de co-MJ** : promotion/rétrogradation de joueurs
- Suivi des PV/PE individuels des joueurs
- **Bonus/malus temporaire** par joueur (MJ uniquement)
- Indicateur de connexion en temps réel par joueur
- **Lobby** : génération d'un code de salle 6 caractères pour réunir plusieurs tables sur la même session, indépendamment du groupe FFXIV local
- **File d'admission** : le MJ voit arriver les demandes (toast, ligne de chat, badge sur l'onglet Groupe) et approuve ou refuse un joueur, ou tout un sous-groupe d'un clic
- **Indicateurs visuels par groupe** : badge coloré `[A]`, `[B]`, `[C]`… et compteur par groupe
- **Persistance du code de lobby** : survit aux rechargements et aux plantages, retour automatique à la reconnexion
- **Retour du MJ** : après un rechargement, les joueurs déjà présents et les demandes en attente sont retrouvés sans que personne ait à se reconnecter
- **Invitation** : une commande à coller dans le chat, `/masterevent join` suivie du code ; les membres du groupe du MJ entrent sans code
- **Passation de la scène** : marqueurs et PNJ passent au nouveau chef du groupe ou au co-MJ, sans rien perdre
- **Retrait de joueur** : expulsion individuelle du lobby avec notification ; un joueur qui se déconnecte n'est pas exclu et peut revenir
- **Demande de jet** : un bouton par joueur dans la liste, pour lui réclamer un jet sans dépendre du clic droit en jeu

### Synchronisation multijoueur

- Communication en temps réel via WebSocket (WSS/TLS)
- Serveur relais dédié en Rust avec gestion de salles par groupe
- **Authentification du MJ** : un jeton local unique est généré à l'installation et vérifié côté serveur (hash SHA-256) pour empêcher qu'un étranger prenne le contrôle d'une session en connaissant simplement son identifiant
- **CORS restrictif** : les requêtes HTTP ne sont acceptées que depuis les origines configurées (`ALLOWED_ORIGINS`) ; les clients natifs (plugin Dalamud) passent toujours
- **Limitation par IP** : maximum 10 connexions WebSocket par minute et 5 créations de salles par heure et par adresse IP, avec un plafond global de salles simultanées ; rouvrir sa propre salle, par exemple après un aller-retour en donjon, n'est pas décompté pendant 30 minutes
- **Salles par code de lobby** (indépendantes du groupe FFXIV), suivi automatique des joueurs des autres groupes, identification par groupe d'origine
- **Lobby avec file d'admission** (protocole 2) : un joueur extérieur au groupe demande à entrer, le MJ voit la demande et l'approuve ou la refuse ; approuver un chef de groupe fait entrer tous ses coéquipiers sans nouvelle demande
- **Index party vers lobby** : un membre resté dans la salle de sa party est redirigé vers le lobby rejoint par son chef, sans avoir à connaître le code
- **Liste des présents à l'arrivée** : un client qui rejoint reçoit les membres déjà dans la salle, et la file d'attente suit le MJ qui revient
- **Demande de jet** : message réservé au MJ et aux promus, diffusé à la table, auquel seul le joueur visé peut répondre
- **Cohabitation de versions** : les clients 1.4.x continuent de fonctionner selon l'ancien protocole, le plancher étant fixé par `MIN_VERSION` côté relais
- **Distinction des déconnexions** volontaires et brutales, avec notification adaptée
- **Diffusions groupées** : quand plusieurs joueurs arrivent en même temps, le MJ ne renvoie l'état qu'une fois, pour ne pas dépasser la limite de débit du relais
- **Reconnexion automatique** avec backoff exponentiel (2s à 30s)
- **Récupération de session** : cache serveur + cache local en cas de crash
- **Shutdown gracieux** : à l'arrêt du serveur, les clients connectés reçoivent une frame Close propre avant coupure
- Notifications de connexion/déconnexion en chat, limitées à une ligne par joueur toutes les 30 secondes
- **API REST** pour l'export/import/mise à jour de modèles (`POST /api/templates`, `GET /api/templates/{code}`, `PUT /api/templates/{code}`, `GET /api/templates/{code}/version`)

### Ashfall Connect

- **Liaison de compte** : depuis « Réglages → Ashfall Connect », le plugin demande au relais un code à 8 caractères que l'utilisateur colle sur [Ashfall Connect](https://connect.ashfall-codex.dev/link). Le compte est ancré sur le jeton d'autorisation local — le relais n'en connaît que le hash SHA-256 et émet en échange un identifiant public opaque (`ME-XXXXXXXX`)
- **Coffre synchronisé** : fiches de stats et modèles d'événement sont poussés vers le relais à chaque sauvegarde, et récupérés au démarrage puis toutes les 5 minutes
- **Édition depuis le web** : les mêmes fiches et modèles sont modifiables depuis la section MasterEvent d'Ashfall Connect ; les changements redescendent en jeu à la synchronisation suivante
- **Suppressions propagées** dans les deux sens via des marqueurs de suppression conservés 30 jours
- **Interrupteur global** : la synchronisation se coupe à tout moment sans perte de données de part et d'autre
- **Garde-fou** : tout contenu ressemblant à un secret (hash SHA-256, jeton, mot de passe) bloque l'envoi
- API REST du coffre : `POST /api/account/register`, `GET /api/cloud/documents`, `PUT|DELETE /api/cloud/documents/{kind}/{name}`, `POST /api/connect/generate-link-code`, `GET /api/connect/link-status/{code}`, `GET /api/connect/my-status`

### Météo et heure éorzéenne

- **Contrôle de la météo** : changement du temps affiché en jeu (dégagé, pluie, orage, brouillard…)
- **Contrôle de l'heure** : gel de l'heure éorzéenne à une valeur choisie (0h-23h)
- **Entièrement autonome** : aucune dépendance externe (ni Weatherman, ni Brio). Hook direct sur les fonctions du jeu + patch mémoire sur le rendu
- **Avertissement intégré** en début d'onglet : la coexistence avec d'autres plugins qui modifient la météo (Weatherman, Brio en mode GPose, etc.) peut entrer en conflit
- **Listes de météo par zone** chargées depuis les données Lumina du jeu
- **Synchronisation** : météo et heure diffusées à tous les joueurs connectés via le relay
- **Réinitialisation** : retour instantané à la météo naturelle et à l'heure normale du jeu (force le recalcul via `WeatherManager.GetCurrentWeather()`)

### Presets

- Sauvegarde de l'état complet des marqueurs en preset nommé
- Chargement et suppression de presets
- Stockage local en JSON

### Apparence

- **Effet de transparence** réglé d'un seul curseur à 41 crans (un tous les 2,5 %), au milieu par défaut
- **Tout à gauche** : verre clair, fond très transparent, sans flou
- **Vers la droite** : le verre se teinte et se dépolit, le décor derrière les fenêtres est flouté avec un grain fin
- **Tout à droite** : fond entièrement opaque, flou coupé
- Le texte, les boutons et les onglets restent opaques à toutes les positions

### Localisation

- **Français** (langue par défaut)
- **English**
- Changement de langue à chaud depuis les paramètres

### Conformité RGPD

- **Consentement intégré** dans l'assistant de configuration au premier lancement
- Consentement versionné (v3) et révocable depuis les réglages
- Données de session supprimées à la déconnexion ; seuls les modèles partagés en permanence sont conservés sur le serveur
- Journalisation anonymisée (hash SHA-256 uniquement, rotation quotidienne avec rétention 7 jours)
- Information complète sur les droits (accès, effacement, opposition)
- Données transmises : nom de personnage, identifiant de groupe, données des marqueurs (PV, PE, attitude, bouclier), fiches de personnage, jets de dés, modèles, paramètres de météo, identifiant anonymisé, jeton d'autorisation du MJ (envoyé en clair sur TLS, jamais stocké en clair côté serveur — seul son hash SHA-256 l'est)

## Architecture

Le projet est composé de deux parties, chacune dans son dépôt :

| Composant | Technologie | Description |
|---|---|---|
| `MasterEvent/` (ce dépôt) | C# / .NET 10 / Dalamud API 15 | Plugin FFXIV (tourne dans le jeu) |
| [MasterEventRelay](https://github.com/Ashfall-Codex/MasterEventRelay) | Rust / Axum / SQLite | Serveur relais de synchronisation |

### Plugin (C#)

- **Point d'entrée** : `Plugin.cs` — enregistre la commande `/masterevent` (+ alias), les hooks UI et le tick framework
- **Rôles** : Chef de groupe = MJ, autres = Joueurs. Mode solo = MJ local
- **Communication** : Messages JSON via WebSocket, thread-safe avec `ConcurrentQueue`
- **UI** : ImGui avec thème rouge/sombre, fenêtres MJ, Joueur et Notes séparées, assistant de configuration dédié, overlay d'annonce, overlay de tour et bandeau tactique. Les overlays ne sont peints qu'une fois un personnage en jeu
- **Effet de transparence** : `BackdropBlur` floute l'image du jeu fournie par Dalamud (`CreateFromImGuiViewportAsync`, prise avant le rendu ImGui) en dual Kawase sur D3D11 (TerraFX), une seule fois par image quel que soit le nombre de fenêtres, puis chaque fenêtre en affiche la portion qui lui correspond. Aucun hook du jeu ; en cas d'erreur graphique, retour à la simple transparence. `GlassSlider` dessine le curseur
- **PNJ** (`Services/Npc/`) : `NpcManager` (cycle de vie, 8 instances maximum), `NpcInstance` (écriture directe des structures du jeu pour l'apparence, l'emote et la position), `NpcSpawnGuard` (contextes interdits), `NpcSyncCoordinator` (émission et réception des répliques), `NpcPresetStore` (presets locaux), `NpcModService`, `NpcModStore` et `NpcModTransfer` (import MCDF, cache local et fichiers du relais)
- **Combat** : `TacticalOverlay` (bandeau et barres de vie flottantes), `TacticalCameraService` (hook sur la rotation automatique de caméra), `MovementTracker` (quota en yalms et tracé au sol), `CombatNamePlateService`, `PlayDeadService`
- **Interopérabilité** : `API/Glamourer`, `API/Penumbra` et `API/CustomizePlus` (apparence des PNJ moddés), `MasterEventIpcProvider` (ce que MasterEvent annonce aux autres plugins), `UmbraProfileIpc` et `UmbraPortraitCache` (profils RP et portraits repris d'UmbraSync), `PartyContextMenu` (entrées au clic droit)
- **Second écran** (`Services/Remote/`) : `LocalGmServer` (HTTP et WebSocket sur `127.0.0.1`, lien à usage unique), `GmSnapshotBuilder` (instantané de la Scène), `GmRemoteBridge` (publication et commandes depuis le tick framework), `RemoteCommandRunner` (règles propres à la page) ; les gestes passent par `SceneActions`, partagé avec l'onglet Scène ; la page vit dans `Resources/Web/`
- **Fenêtres annexes** : `PlayerSheetWindow` (fiche d'un joueur), `RollRequestWindow` (demande de jet), `ChangelogWindow` et `ChangelogService` (notes de version embarquées)
- **Modèles** : `EventTemplate` (définition d'événement, avec versioning et statut abonnement), `PlayerSheet` (fiche personnage, synchronisée avec son modèle parent), `StatDefinition` / `StatValue`, `CounterDefinition` / `CustomCounter`, `TurnState` / `TurnEntry` / `TurnGroup`, `SharedTemplate`, `NpcAppearance` / `NpcSyncData` / `NpcPreset`, `NotesDocument`
- **Persistance** : Config Dalamud (jeton d'autorisation du MJ, paramètres généraux, fiche par défaut et modèle actif par personnage), presets/modèles/fiches/partages en JSON local via un helper unifié `JsonFileStore`

### Serveur relais

Le relais vit dans son propre dépôt, [MasterEventRelay](https://github.com/Ashfall-Codex/MasterEventRelay), qui décrit son fonctionnement, sa configuration et son déploiement. Il se met à jour tout seul en production à chaque fusion sur sa branche `main`.

## Build

### Plugin
```bash
dotnet build MasterEvent/MasterEvent.csproj
```
Nécessite .NET 10.x SDK et Dalamud API 15 (via XIV on Mac ou équivalent).

### Serveur relais
Voir le dépôt [MasterEventRelay](https://github.com/Ashfall-Codex/MasterEventRelay).

## Commandes

| Commande | Description |
|---|---|
| `/masterevent` | Ouvre la fenêtre principale (MJ ou joueur selon le rôle) |
| `/masterevent joueur` | Ouvre/ferme la vue joueur |
| `/masterevent join <code>` | Rejoint un lobby |
| `/masterevent overlay` | Active/désactive le bandeau tactique |
| `/masterevent camera` | Active/désactive la caméra tactique |
| `/masterevent config` | Ouvre les paramètres |
| `/masterevent help` | Affiche l'aide |
| `/mevent` | Alias court de `/masterevent` (accepte les mêmes sous-commandes) |

### Commandes debug (mode debug activé)

| Commande | Description |
|---|---|
| `/masterevent connect` | Connexion manuelle au relais |
| `/masterevent disconnect` | Déconnexion du relais |
| `/masterevent mj` | Basculer en vue MJ |

## Licence

MasterEvent est sous licence **GPL v3** (voir `LICENSE`), avec des termes additionnels au titre de la section 7 : conservation de l'attribution à Ashfall Codex, versions modifiées clairement identifiées comme telles, et aucun droit sur les noms MasterEvent et Ashfall Codex. Voir [ADDITIONAL-TERMS.md](ADDITIONAL-TERMS.md).

Le serveur relais est un projet distinct, sous licence PolyForm Noncommercial 1.0.0 : voir [MasterEventRelay](https://github.com/Ashfall-Codex/MasterEventRelay).
