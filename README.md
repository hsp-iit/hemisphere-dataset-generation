<p align="center">
  <h1 align="center">Continuous Wrist Control on the Hannes Prosthesis: <br>a Vision-based Shared Autonomy Framework</h1>
  <p align="center">
    <a href="https://federicovasile1.github.io">Federico Vasile</a>,
    <a href="https://www.iit.it/it/people-details/-/people/elisa-maiettini">Elisa Maiettini</a>,
    <a href="https://scholar.google.it/citations?user=8EKDQjcAAAAJ&hl=it">Giulia Pasquale</a>,
    <a href="https://www.iit.it/it/people-details/-/people/nicolo-boccardo">Nicolò Boccardo</a>,
    <a href="https://hsp.iit.it/people-details/-/people/lorenzo-natale">Lorenzo Natale</a>
  </p>
  <p align="center">
    <a href='https://arxiv.org/abs/2502.17265'>
      <img src='https://img.shields.io/badge/Paper-PDF-red?style=flat&logo=arXiv&logoColor=red' alt='Paper PDF'>
    </a>
    <a href='https://hsp-iit.github.io/hannes-wrist-control/' style='padding-left: 0.5rem;'>
      <img src='https://img.shields.io/badge/Project-Page-blue?style=flat&logo=Google%20chrome&logoColor=blue' alt='Project Page'>
    </a>
  </p>
   
  <p align="center">
    <b>TL;DR: Synthetic dataset generation of object-centric scenes for grasping</b>
    <br><br>
    <img src="teaser.gif">
  </p>
  <p align="center">
    <i>(check out also our <a href="https://github.com/hsp-iit/dinoDet">dinoDet</a> for instance segmentation, the <a href="https://github.com/hsp-iit/hannes-wrist-control">simulation environment</a> for wrist control on the Hannes prosthetic hand and the <a href="https://zenodo.org/records/17199591">iHannes dataset</a> used for evaluation)</i>
  </p>
</p>

## Getting started
The project uses Unity 2021.3.28.f1. Find the version [here](https://unity3d.com/get-unity/download/archive) and click on the `Unity Hub` button to download.

## Installation
- Install [Git LFS](https://docs.github.com/en/repositories/working-with-files/managing-large-files/installing-git-large-file-storage). 
- Open a Command Prompt and run `git lfs install` to initialize it.<br>Then, clone the repository: `git clone https://github.com/hsp-iit/hemisphere-dataset-generation`
- Go on the Unity Hub, click on Open and locate the downloaded repository.

## Generate the dataset

For a quick start, open the Unity project and press the **Play** button.

The dataset generation pipeline supports *domain randomization* and *several scenes* (e.g., table-top, outdoor). 

Walk through the `PerceptionCamera` GameObject to set the parameters for the dataset generation, such as the labels required (e.g., segmentation, depth, normals) and the `SimulationEnvironment` GameObject for the scene parameters (e.g., number of objects, randomization components).


## Citation
If you find our work useful, please consider citing our paper as follows:
```
@inproceedings{vasile2025continuous,
  title={Continuous Wrist Control on the Hannes Prosthesis: a Vision-based Shared Autonomy Framework},
  author={Vasile, Federico and Maiettini, Elisa and Pasquale, Giulia and Boccardo, Nicol{\`o} and Natale, Lorenzo},
  booktitle={2025 IEEE International Conference on Robotics and Automation (ICRA)},
  pages={},
  year={2025},
}
```

## Mantainer
This repository is mantained by:
| | |
|:---:|:---:|
| [<img src="https://github.com/FedericoVasile1.png" width="40">](https://github.com/FedericoVasile1) | [@FedericoVasile1](https://github.com/FedericoVasile1) |
